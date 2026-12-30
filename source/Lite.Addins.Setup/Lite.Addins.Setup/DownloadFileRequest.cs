//
// WebRequestWrapper.cs
//
// Author:
//       Matt Ward <matt.ward@microsoft.com>
//
// Copyright (c) 2018 Microsoft
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Lite.Addins.Setup
{
  internal abstract class DownloadFileRequest : IDisposable
  {
    public abstract int ContentLength { get; }

    public abstract Stream Stream { get; }

    public static Task<DownloadFileRequest> DownloadFile(string url, bool noCache, CancellationToken token = default)
    {
      if (HttpClientProvider.HasCustomCreation || !WebRequestHelper.HasCustomRequestHandler)
        return HttpClientDownloadFileRequest.Create(url, noCache, token);

      return WebRequestDownloadFileRequest.Create(url, noCache, token);
    }

    public abstract void Dispose();
  }

  internal class HttpClientDownloadFileRequest : DownloadFileRequest
  {
    private HttpClient _client;
    private HttpResponseMessage _response;
    private Stream _stream;

    public override int ContentLength
    {
      get { return (int)Math.Min(_response.Content.Headers.ContentLength ?? -1, int.MaxValue); }
    }

    public override Stream Stream
    {
      get { return _stream; }
    }

    public static Task<DownloadFileRequest> Create(string url, bool noCache, CancellationToken token = default)
    {
      // Use Task.Run to avoid hanging the UI thread when waiting for the GetAsync method to return
      // with the response for an .mpack file download.
      return Task.Run<DownloadFileRequest>(async () =>
      {
        var client = HttpClientProvider.CreateHttpClient(url);
        HttpResponseMessage response = null;
        try
        {
          using var request = new HttpRequestMessage(HttpMethod.Get, url);
          if (noCache)
            request.Headers.Pragma.ParseAdd("no-cache");

          response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
          response.EnsureSuccessStatusCode();
          var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
          return new HttpClientDownloadFileRequest
          {
            _client = client,
            _response = response,
            _stream = stream
          };
        }
        catch
        {
          response?.Dispose();
          client.Dispose();
          throw;
        }
      }, token);
    }

    public override void Dispose()
    {
      _stream?.Dispose();
      _response?.Dispose();
      _client.Dispose();
    }
  }

  internal class WebRequestDownloadFileRequest : DownloadFileRequest
  {
    private WebResponse _response;
    private Stream _stream;

    public override int ContentLength
    {
      get { return (int)_response.ContentLength; }
    }

    public override Stream Stream
    {
      get { return _stream; }
    }

    public static Task<DownloadFileRequest> Create(string url, bool noCache, CancellationToken token = default)
    {
      var response = WebRequestHelper.GetResponse(
#pragma warning disable SYSLIB0014 // Existing proxy callbacks require an HttpWebRequest factory.
        () => (HttpWebRequest)WebRequest.Create(url),
#pragma warning restore SYSLIB0014
        r =>
        {
          if (noCache)
            r.Headers["Pragma"] = "no-cache";
        }, token
      );

      var request = new WebRequestDownloadFileRequest
      {
        _response = response,
        _stream = response.GetResponseStream()
      };

      return Task.FromResult<DownloadFileRequest>(request);
    }

    public override void Dispose()
    {
      _stream?.Dispose();
      _response.Dispose();
    }
  }
}
