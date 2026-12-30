using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Lite.Addins.Setup;
using NUnit.Framework;

namespace UnitTests;

[TestFixture, NonParallelizable]
public class DownloadTests
{
  const string Url = "https://example.invalid/test.mpack";

  sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
      => send(request, token);
  }

  [TearDown]
  public void ResetHandlers()
  {
    HttpClientProvider.SetHttpClientFactory(null);
    WebRequestHelper.SetRequestHandler(null);
  }

  [Test]
  public async Task ModernHandlerTakesPriorityAndReceivesCachePolicy()
  {
    WebRequestHelper.SetRequestHandler((create, prepare, token) => throw new AssertionException("Unexpected legacy handler"));
    HttpClientProvider.SetHttpClientFactory(url => new HttpClient(new Handler((request, token) =>
    {
      Assert.That(request.RequestUri.AbsoluteUri, Is.EqualTo(Url));
      Assert.That(request.Headers.Pragma.ToString(), Is.EqualTo("no-cache"));
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("package") });
    })));

    using var download = await DownloadFileRequest.DownloadFile(Url, true);
    using var stream = new StreamReader(download.Stream);
    Assert.That(await stream.ReadToEndAsync(), Is.EqualTo("package"));
  }

  [Test]
  public void LegacyProxyHandlerStillReceivesPreparedRequest()
  {
    WebRequestHelper.SetRequestHandler((create, prepare, token) =>
    {
      var request = create();
      prepare(request);
      Assert.That(request.RequestUri.AbsoluteUri, Is.EqualTo(Url));
      Assert.That(request.Headers["Pragma"], Is.EqualTo("no-cache"));
      throw new WebException("Test proxy challenge");
    });
    Assert.ThrowsAsync<WebException>(async () => await DownloadFileRequest.DownloadFile(Url, true));
  }

  [Test]
  public async Task CancellationReachesTheActiveRequest()
  {
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    HttpClientProvider.SetHttpClientFactory(url => new HttpClient(new Handler(async (request, token) =>
    {
      started.SetResult();
      await Task.Delay(Timeout.Infinite, token);
      return new HttpResponseMessage();
    })));
    var pending = DownloadFileRequest.DownloadFile(Url, false, cancellation.Token);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    cancellation.Cancel();
    Assert.CatchAsync<OperationCanceledException>(async () => await pending.WaitAsync(TimeSpan.FromSeconds(5)));
  }

  [Test]
  public async Task HttpErrorsCompleteCallbacksWithoutCachingErrorPages()
  {
    var directory = Directory.CreateTempSubdirectory();
    try
    {
      var repository = new Repository { Url = Url, CachedFilesDir = directory.FullName };
      HttpClientProvider.SetHttpClientFactory(url => new HttpClient(new Handler((request, token) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("error") }))));
      var finished = new TaskCompletionSource<IAsyncResult>(TaskCreationOptions.RunContinuationsAsynchronously);
      repository.BeginDownloadSupportFile("image.png", result => finished.SetResult(result), null);
      var result = await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
      var error = Assert.Throws<HttpRequestException>(() => repository.EndDownloadSupportFile(result));
      Assert.That(error.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
      Assert.That(directory.GetFiles(), Is.Empty);
    }
    finally
    {
      directory.Delete(true);
    }
  }
}
