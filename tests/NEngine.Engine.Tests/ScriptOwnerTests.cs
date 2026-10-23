using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class ScriptOwnerTests
{
    [Fact]
    public void Prepared_entry_is_inside_the_existing_deadline_and_interrupt_resets_before_next_tick()
    {
        using var owner = new ScriptOwner("let memory={n:0};function loop(){memory.n++;}", new(30));
        owner.PrepareEntry("(()=>{let calls=0;return ()=>{if(calls++===0)while(true){}};})()");
        var first = owner.Tick(30, Array.Empty<object>());
        Assert.True(first.Limited);
        Assert.True(first.WatchdogExpired);
        Assert.Equal("prepare", first.Execution.ExceptionPhase);
        Assert.Equal(30, first.UsedMs);
        Assert.Null(first.Serialized);
        var next = owner.Tick(30, Array.Empty<object>());
        Assert.False(next.Limited);
        Assert.Equal("{\"n\":1}", next.Serialized);
        Assert.Equal(next.WallMs, next.UsedMs);
    }

    [Fact]
    public void StackLimitResetSurvivesGarbageCollection()
    {
        // ClearScript 7.5.1 aborts natively here (upstream #718); 7.5.1.1 fixes ResetStackLimit.
        using var engine = new Microsoft.ClearScript.V8.V8ScriptEngine
        {
            MaxRuntimeStackUsage = (UIntPtr)(512 * 1024)
        };
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(42, engine.Evaluate("6 * 7"));
            engine.CollectGarbage(true);
        }
    }

    [Fact]
    public void WatchdogRetriesAnInterruptMissedBetweenNativeCalls()
    {
        using var resumed = new ManualResetEventSlim();
        var attempts = 0;
        using var watchdog = new TickWatchdog(() =>
        {
            if (Interlocked.Increment(ref attempts) == 2) resumed.Set();
        });
        watchdog.Begin(System.Diagnostics.Stopwatch.GetTimestamp(), 5);
        Assert.True(resumed.Wait(800, TestContext.Current.CancellationToken));
        Assert.True(watchdog.End());
    }

    [Fact]
    public void IsolatesKeepIndependentGlobalsAndTickState()
    {
        const string module = "let memory = {n: 0}; function loop() { memory.n++; }";
        using var first = new ScriptOwner(module, new ScriptParameters());
        using var second = new ScriptOwner(module, new ScriptParameters());
        Assert.Equal("{\"n\":1}", first.Tick().Serialized);
        Assert.Equal("{\"n\":2}", first.Tick().Serialized);
        Assert.Equal("{\"n\":1}", second.Tick().Serialized);
    }

    [Theory]
    [InlineData("while (true) {}")]
    [InlineData("let memory = {}; function loop() { while (true) {} }")]
    [InlineData("let memory = {toJSON() { while (true) {} }}; function loop() {}")]
    [InlineData("let memory = {get toJSON() { while (true) {} }}; function loop() {}")]
    [InlineData("let memory = {get x() { while (true) {} }}; function loop() {}")]
    public void EntireTickIsInterruptible(string module)
    {
        using var owner = new ScriptOwner(module, new ScriptParameters(30));
        var tick = owner.Tick();
        Assert.True(tick.Limited);
        Assert.Null(tick.Serialized);
        Assert.Equal(30, tick.UsedMs);
        Assert.InRange(tick.WallMs, 29, 800);
        Assert.True(tick.WatchdogExpired);
        Assert.Equal(30, tick.WatchdogLimitMs);
        Assert.NotNull(tick.WatchdogInterruptMs);
        Assert.InRange(tick.WatchdogInterruptMs.Value, 0, tick.WallMs);
    }

    [Fact]
    public void InterruptCannotBeCaughtAndDoesNotLeakIntoNextTick()
    {
        using var owner = new ScriptOwner("""
            let memory = {}, calls = 0;
            function loop() {
                if (calls++ === 0) { try { while (true) {} } catch (_) { memory.escaped = true; } }
                memory.calls = calls;
            }
            """, new ScriptParameters(30));
        Assert.True(owner.Tick().Limited);
        for (var i = 2; i < 20; i++)
        {
            var tick = owner.Tick();
            Assert.False(tick.Limited);
            Assert.False(tick.WatchdogExpired);
            Assert.Null(tick.WatchdogInterruptMs);
            Assert.Null(tick.Error);
            Assert.Equal($"{{\"calls\":{i}}}", tick.Serialized);
        }
    }

    [Fact]
    public void GetUsedIncludesInitializationAndSerializationAndScalesWallTime()
    {
        using var owner = new ScriptOwner("""
            while (getUsed() < 5) {}
            let memory = {toJSON() { while (getUsed() < 20) {} return {used: getUsed()}; }};
            function loop() { while (getUsed() < 10) {} }
            """, new ScriptParameters(100, Speed: 2));
        var tick = owner.Tick();
        Assert.False(tick.Limited);
        Assert.Null(tick.Error);
        Assert.InRange(tick.UsedMs, 20, 100);
        Assert.Equal(tick.WallMs * 2, tick.UsedMs);
        Assert.Equal(50, tick.WatchdogLimitMs);
    }

    [Fact]
    public void HeapLimitInterruptsRatherThanKillingTheProcess()
    {
        using var owner = new ScriptOwner("""
            let memory = {}, arrays = [];
            function loop() { while (true) arrays.push(new Array(10000).fill(42)); }
            """, new ScriptParameters(1000, HeapMiB: 8));
        var tick = owner.Tick();
        Assert.True(tick.Limited);
        Assert.NotNull(tick.Error);
        Assert.Null(tick.Serialized);
    }

    [Fact]
    public void StackLimitStopsRecursionWithoutKillingTheProcess()
    {
        using var owner = new ScriptOwner("""
            let memory = {};
            function recurse() { return recurse() + 1; }
            function loop() { recurse(); }
            """, new ScriptParameters(StackBytes: 64 * 1024));
        var tick = owner.Tick();
        Assert.NotNull(tick.Error);
        Assert.True(tick.Limited, tick.ToString());
        Assert.Null(tick.Serialized);
        Assert.InRange(tick.WallMs, 0, 800);
    }
}

// Wall-clock quotas are real: unrelated CPU-heavy tests must not compete with the timing probes.
[CollectionDefinition(DisableParallelization = true)]
public sealed class ScriptTimingCollection { }
