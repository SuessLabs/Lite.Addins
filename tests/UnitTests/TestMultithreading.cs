

using System;
using System.IO;
using NUnit.Framework;
using Lite.Addins;
using SimpleApp;
using System.Threading;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

namespace UnitTests
{
  /// <summary>Exercises extension reads and notifications during concurrent registry changes.</summary>
  [TestFixture ()]
  public class TestMultiThreading: TestBase
  {
    const int WorkerCount = 50;
    const string HelloWorld = "SimpleApp.HelloWorldExtension";
    const string FileContent = "SimpleApp.FileContentExtension";
    const string Writers = "/SimpleApp/Writers";
    const string ConditionedWriters = "/SimpleApp/ConditionedWriters";
    const string InitialCondition = "res";

    /// <summary>Initializes the shared test registry and its condition.</summary>
    public override void Setup ()
    {
      base.Setup ();
      GlobalInfoCondition.Value = InitialCondition;
    }

    /// <summary>Restore the shared fixture after all workers exit, including on assertion failures.</summary>
    [TearDown]
    public void RestoreRegistry ()
    {
      AddinManager.Registry.GetAddin (HelloWorld).Enabled = true;
      AddinManager.Registry.GetAddin (FileContent).Enabled = true;
      GlobalInfoCondition.Value = InitialCondition;
    }

    /// <summary>Checks that all readers observe condition changes.</summary>
    [Test]
    public void ChildConditionAttributeMultithread ()
    {
      using var testData = new TestData();

      GlobalInfoCondition.Value = "";

      // Threads check the number of nodes in /SimpleApp/ConditionedWriters, which changes
      // from 0 to 1 as the GlobalInfoCondition condition changes

      testData.StartThreads (RunChildConditionAttributeTest);

      for (int n = 0; n < 20; n++) {
        Console.WriteLine ("Step " + n);
        testData.CheckCounters (0, 10000);

        GlobalInfoCondition.Value = "foo";

        testData.CheckCounters (1, 10000);

        GlobalInfoCondition.Value = "";
      }
    }

    /// <summary>Polls writers in the default context.</summary>
    void RunChildConditionAttributeTest (int index, TestData data)
    {
      while (!data.Stopped) {
        var writers = AddinManager.GetExtensionObjects<IWriter> (ConditionedWriters);
        data.ReportRead(index, writers.Length);
      }
    }

    /// <summary>Checks the writer count after disabling each add-in.</summary>
    [Test]
    public void EnableDisableMultithread ()
    {
      int steps = 20;

      using var testData = new TestData();

      testData.StartThreads ((index, data) => {
        while (!data.Stopped) {
          LoadAll(AddinManager.GetExtensionNodes<ItemSetNode>("/SimpleApp/ItemTree"));
          var writers = AddinManager.GetExtensionObjects<IWriter> (Writers);
          data.ReportRead(index, writers.Length);
        }
        data.Report(index, 0);
      });

      for (int n = 0; n < steps; n++) {
        Console.WriteLine ("Step " + n);

        testData.CheckCounters (4, 10000);

        var ainfo1 = AddinManager.Registry.GetAddin (HelloWorld);
        ainfo1.Enabled = false;

        testData.CheckCounters (3, 10000);

        var ainfo2 = AddinManager.Registry.GetAddin (FileContent);
        ainfo2.Enabled = false;

        testData.CheckCounters (2, 10000);

        ainfo1.Enabled = true;
        ainfo2.Enabled = true;
      }

      testData.Stopped = true;
      testData.CheckCounters(0, 10000);
    }

    /// <summary>Loads all nested items to exercise concurrent tree traversal.</summary>
    void LoadAll(IEnumerable<ExtensionNode> nodes)
    {
      // <summary>Force lazy child nodes to load while writers are being toggled.</summary>
      foreach (var n in nodes.OfType<ItemSetNode>())
        LoadAll(n.GetChildNodes());
    }

    /// <summary>Checks notification counts while workers toggle add-ins concurrently.</summary>
    [Test]
    public void EventsMultithread()
    {

      int totalAdded = 0;
      int totalRemoved = 0;
      int nodesCount = 0;
      int minCount = 0;
      int maxCount = 0;

      var node = AddinManager.GetExtensionNode(Writers);

      nodesCount = 0;

      node.ExtensionNodeChanged += (s, args) =>
      {
        if (args.Change == ExtensionChange.Add)
        {
          nodesCount++;
          totalAdded++;
        }
        else
        {
          nodesCount--;
          totalRemoved++;
        }

        if (nodesCount < minCount)
          minCount = nodesCount;
        if (nodesCount > maxCount)
          maxCount = nodesCount;
      };

      Assert.AreEqual(4, nodesCount);

      minCount = 4;
      maxCount = 4;
      totalAdded = 0;
      totalRemoved = 0;

      var ainfo1 = AddinManager.Registry.GetAddin(HelloWorld);
      var ainfo2 = AddinManager.Registry.GetAddin(FileContent);

      using var enablers = new TestData();

      enablers.StartThreads((index, data) =>
      {
        var random = new Random(10000 + index);
        int iterations = 100;
        while (--iterations > 0)
        {
          var action = random.Next(4);
          switch (action)
          {
            case 0: ainfo1.Enabled = false; break;
            case 1: ainfo1.Enabled = true; break;
            case 2: ainfo2.Enabled = false; break;
            case 3: ainfo2.Enabled = true; break;
          }
        }
        data.Report(index, 1);
      });

      enablers.CheckCounters(1, 100000);

      // Go back to the initial status

      ainfo1.Enabled = true;
      ainfo2.Enabled = true;

      // If all events have been sent correctly, the node count should have never gone below 2 and over 4.

      Assert.That(nodesCount, Is.EqualTo(4));
      Assert.That(totalAdded, Is.AtLeast(100));
      Assert.That(totalAdded, Is.EqualTo(totalRemoved));
      Assert.That(minCount, Is.AtLeast(2));
      Assert.That(maxCount, Is.AtMost(4));
    }

    /// <summary>Checks that condition changes reach every extension context.</summary>
    [Test]
    public void ChildConditionWithContextMultithread ()
    {
      using var testData = new TestData();

      GlobalInfoCondition.Value = "";

      testData.StartThreads (RunChildConditionWithContextMultithread);

      for (int n = 0; n < 20; n++) {
        Console.WriteLine ("Step " + n);
        testData.CheckCounters (0, 10000);

        GlobalInfoCondition.Value = "foo";

        testData.CheckCounters (1, 10000);

        GlobalInfoCondition.Value = "";
      }
    }

    /// <summary>Polls writers in a worker-specific extension context.</summary>
    void RunChildConditionWithContextMultithread (int index, TestData data)
    {
      var ctx = AddinManager.CreateExtensionContext ();
      var writers = ctx.GetExtensionNode (ConditionedWriters);
      while (!data.Stopped) {
        data.ReportRead(index, writers.GetChildNodes().Count);
      }
    }

    /// <summary>Publishes each worker's latest observation and stops workers before fixture cleanup.</summary>
    sealed class TestData : IDisposable
    {
      readonly Thread[] _workers = new Thread[WorkerCount];
      readonly int[] _counters = new int[WorkerCount];
      public volatile bool Stopped;

      /// <summary>Publishes one worker's result to the test thread.</summary>
      public void Report(int index, int value) => Volatile.Write(ref _counters[index], value);

      /// <summary>Pause between reads so 50 busy readers cannot starve the writer on small runners.</summary>
      public void ReportRead(int index, int value)
      {
        Report(index, value);
        Thread.Sleep(1);
      }

      /// <summary>Waits for every worker to observe the expected count before the next change.</summary>
      public void CheckCounters(int expectedResult, int timeout)
      {
        var sw = Stopwatch.StartNew();
        int pending;
        do {
          pending = 0;
          while (pending < WorkerCount && Volatile.Read(ref _counters[pending]) == expectedResult)
            pending++;
          if (pending == WorkerCount)
            return;
          Thread.Sleep(10);
        } while (sw.ElapsedMilliseconds < timeout);

        Assert.Fail($"Worker {pending} expected {expectedResult}, observed {Volatile.Read(ref _counters[pending])} after {timeout} ms.");
      }

      /// <summary>Stops and joins all started workers even when a check times out.</summary>
      public void Dispose()
      {
        Stopped = true;
        var timer = Stopwatch.StartNew();
        const int shutdownTimeout = 10000;
        // <summary>Wait for active readers before the next test resets shared state.</summary>
        foreach (var worker in _workers)
        {
          int remaining = Math.Max(0, shutdownTimeout - (int)timer.ElapsedMilliseconds);
          if (worker != null && !worker.Join(remaining))
            Assert.Fail("Worker failed to stop before fixture cleanup.");
        }
      }

      /// <summary>Starts dedicated workers with an unset count until their first observation.</summary>
      public void StartThreads(Action<int, TestData> threadAction)
      {
        Array.Fill(_counters, -1);
        for (int n = 0; n < WorkerCount; n++) {
          var index = n;
          var worker = new Thread(() => threadAction(index, this)) { IsBackground = true };
          worker.Start();
          _workers[n] = worker;
        }
      }
    }
  }
}
