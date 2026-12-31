using System.Reflection;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace EnbNext.Net7.Tests;

/// <summary>How a project of tests is run: as xunit does it, and behind the last test it is red when one of them asked for the player's own folder (<see cref="EnbTestOwnPlaces"/>), also when what the test ran took the fault and went on. Where the game is not installed, a test that asked for it is skipped, whatever kind of test it is; where it has to be there (<see cref="EnbTestInstallation.Needed"/>) the run is red without it.</summary>
public sealed class EnbTestRun(IMessageSink messages) : XunitTestFramework(messages)
{
    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName name) => new Executor(name, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class Executor(AssemblyName name, ISourceInformationProvider sources, IMessageSink messages) : XunitTestFrameworkExecutor(name, sources, messages)
    {
        protected override async void RunTestCases(IEnumerable<IXunitTestCase> tests, IMessageSink told, ITestFrameworkExecutionOptions options)
        {
            using var runner = new Runner(TestAssembly, tests, DiagnosticMessageSink, told, options);
            await runner.RunAsync();
        }
    }

    private sealed class Runner(ITestAssembly assembly, IEnumerable<IXunitTestCase> tests, IMessageSink messages, IMessageSink told, ITestFrameworkExecutionOptions options) : XunitTestAssemblyRunner(assembly, tests, messages, told, options)
    {
        protected override async Task<RunSummary> RunTestCollectionsAsync(IMessageBus bus, CancellationTokenSource stop)
        {
            var told = new Told(bus);
            var sum = await base.RunTestCollectionsAsync(EnbTestInstallation.Without is null ? bus : told, stop); // where the game is, a red one stays red
            (sum.Failed, sum.Skipped) = (sum.Failed - told.Skipped, sum.Skipped + told.Skipped);
            if (EnbTestInstallation.Needed && EnbTestInstallation.Real is null)
            {
                var first = TestCases.First();
                bus.QueueMessage(new TestFailed(new XunitTest(first, first.DisplayName), 0m, "", new InvalidOperationException("THE GAME WAS NOT FOUND, and here every test has to run (ENBNEXT_GAME_NEEDED).")));
                (sum.Total, sum.Failed) = (sum.Total + 1, sum.Failed + 1);
            }

            string[] asked = EnbTestOwnPlaces.Asked;
            // Red once for each way, at the test that asked when its name is in it.
            foreach (string way in asked)
            {
                var one = TestCases.FirstOrDefault(t => way.Contains("." + t.TestMethod.Method.Name, StringComparison.Ordinal)) ?? TestCases.First();
                bus.QueueMessage(new TestFailed(new XunitTest(one, one.DisplayName), 0m, "", new InvalidOperationException("THE PLAYER'S OWN FOLDER WAS ASKED FOR (EnbTestOwnPlaces): " + way)));
                (sum.Total, sum.Failed) = (sum.Total + 1, sum.Failed + 1);
            }

            return sum;
        }
    }

    // What the tests tell on its way out: one that asked for the game itself, and there is none, is a skipped one. Every other red one stays red, whatever ran before it.
    internal sealed class Told(IMessageBus to) : IMessageBus
    {
        private int _skipped;
        public int Skipped => _skipped;

        public bool QueueMessage(IMessageSinkMessage message)
        {
            if (message is not ITestFailed failed || !Asked(failed)) return to.QueueMessage(message);
            Interlocked.Increment(ref _skipped);
            return to.QueueMessage(new TestSkipped(failed.Test, EnbNoGameException.Reason));
        }

        // The fault itself or around it, or in the words of a test that took it and looked at it.
        private static bool Asked(ITestFailed failed) => failed.ExceptionTypes.Contains(typeof(EnbNoGameException).FullName) || failed.Messages.Any(static m => m.Contains(nameof(EnbNoGameException), StringComparison.Ordinal));

        public void Dispose() { } // the run has the other one
    }
}
