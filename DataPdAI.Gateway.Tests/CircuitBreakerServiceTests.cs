using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class CircuitBreakerServiceTests
{
    private static CircuitBreakerService Create(
        int failureThreshold = 5,
        int openDurationSeconds = 30,
        int halfOpenSuccessThreshold = 3)
    {
        var options = Options.Create(new CircuitBreakerOptions
        {
            FailureThreshold = failureThreshold,
            OpenDurationSeconds = openDurationSeconds,
            HalfOpenSuccessThreshold = halfOpenSuccessThreshold
        });

        var logger = LoggerFactory
            .Create(builder => { })
            .CreateLogger<CircuitBreakerService>();

        return new CircuitBreakerService(options, logger);
    }

    private static GpuNode CreateNode() => new()
    {
        Name = "test-node",
        IsHealthy = true,
        MaxConcurrentRequests = 10
    };

    [Fact]
    public void ClosedCircuit_AllowsExecution()
    {
        var breaker = Create();
        var node = CreateNode();

        Assert.Equal(CircuitState.Closed, node.CircuitState);
        Assert.True(breaker.CanExecute(node));
    }

    [Fact]
    public void OpenCircuit_BlocksExecutionBeforeTimeout()
    {
        var breaker = Create(openDurationSeconds: 30);
        var node = CreateNode();

        node.CircuitState = CircuitState.Open;
        node.CircuitOpenedAt = DateTime.UtcNow;

        Assert.False(breaker.CanExecute(node));
        Assert.Equal(CircuitState.Open, node.CircuitState);
    }

    [Fact]
    public void OpenCircuit_TransitionsToHalfOpenAfterTimeout()
    {
        var breaker = Create(openDurationSeconds: 30);
        var node = CreateNode();

        node.CircuitState = CircuitState.Open;
        node.CircuitOpenedAt = DateTime.UtcNow.AddSeconds(-31);

        Assert.True(breaker.CanExecute(node));
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);
        Assert.True(node.HalfOpenProbeInProgress);
    }

    [Fact]
    public void HalfOpenCircuit_AllowsOnlyOneConcurrentProbe()
    {
        var breaker = Create();
        var node = CreateNode();

        node.CircuitState = CircuitState.HalfOpen;

        Assert.True(breaker.CanExecute(node));
        Assert.False(breaker.CanExecute(node));
    }

    [Fact]
    public void HalfOpenCircuit_ClosesAfterRequiredSuccesses()
    {
        var breaker = Create(halfOpenSuccessThreshold: 3);
        var node = CreateNode();

        node.CircuitState = CircuitState.HalfOpen;

        for (var i = 0; i < 3; i++)
        {
            Assert.True(breaker.CanExecute(node));
            breaker.RecordSuccess(node);
        }

        Assert.Equal(CircuitState.Closed, node.CircuitState);
        Assert.Null(node.CircuitOpenedAt);
        Assert.False(node.HalfOpenProbeInProgress);
    }

    [Fact]
    public void HalfOpenCircuit_ReopensImmediatelyOnFailure()
    {
        var breaker = Create();
        var node = CreateNode();

        node.CircuitState = CircuitState.HalfOpen;
        node.CircuitOpenedAt = DateTime.UtcNow.AddMinutes(-1);

        Assert.True(breaker.CanExecute(node));

        breaker.RecordFailure(node);

        Assert.Equal(CircuitState.Open, node.CircuitState);
        Assert.NotNull(node.CircuitOpenedAt);
        Assert.False(node.HalfOpenProbeInProgress);
    }

    [Fact]
    public void ClosedCircuit_OpensAfterFailureThreshold()
    {
        var breaker = Create(failureThreshold: 5);
        var node = CreateNode();

        for (var i = 0; i < 4; i++)
        {
            breaker.RecordFailure(node);
            Assert.Equal(CircuitState.Closed, node.CircuitState);
        }

        breaker.RecordFailure(node);

        Assert.Equal(CircuitState.Open, node.CircuitState);
        Assert.NotNull(node.CircuitOpenedAt);
    }

    [Fact]
    public void HalfOpenCircuit_AllowsAnotherProbeAfterSuccessBelowThreshold()
    {
        var breaker = Create(halfOpenSuccessThreshold: 3);
        var node = CreateNode();

        node.CircuitState = CircuitState.HalfOpen;

        Assert.True(breaker.CanExecute(node));
        breaker.RecordSuccess(node);

        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);
        Assert.False(node.HalfOpenProbeInProgress);

        Assert.True(breaker.CanExecute(node));
    }
}
