using DataPdAI.Gateway.Configuration;
using DataPdAI.Gateway.Models;
using DataPdAI.Gateway.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataPdAI.Gateway.Tests;

public sealed class CircuitBreakerTests
{
    [Fact]
    public void OpensAfterFailureThreshold()
    {
        var breaker = Create(failureThreshold: 3);
        var node = new GpuNode { Name = "n1" };

        Assert.True(breaker.CanExecute(node));
        breaker.RecordFailure(node);
        breaker.RecordFailure(node);
        Assert.Equal(CircuitState.Closed, node.CircuitState);
        breaker.RecordFailure(node);

        Assert.Equal(CircuitState.Open, node.CircuitState);
        Assert.False(breaker.CanExecute(node));
    }

    [Fact]
    public void HalfOpenRecovery_RequiresCanExecuteBetweenProbes_ThenCloses()
    {
        // Real state machine: Closed → Open → HalfOpen → 3 successful probes → Closed
        var breaker = Create(
            failureThreshold: 1,
            openDurationSeconds: 0,
            halfOpenSuccessThreshold: 3);
        var node = new GpuNode { Name = "n1" };

        Assert.True(breaker.CanExecute(node));
        Assert.Equal(CircuitState.Closed, node.CircuitState);

        breaker.RecordFailure(node);
        Assert.Equal(CircuitState.Open, node.CircuitState);

        // openDurationSeconds=0 → first CanExecute transitions Open → HalfOpen and allows a probe
        Assert.True(breaker.CanExecute(node));
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);

        // Probe 1
        Assert.True(breaker.CanExecute(node));
        breaker.RecordSuccess(node);
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);

        // Probe 2 — must be allowed after first success (regression for stuck HalfOpen)
        Assert.True(breaker.CanExecute(node));
        breaker.RecordSuccess(node);
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);

        // Probe 3
        Assert.True(breaker.CanExecute(node));
        breaker.RecordSuccess(node);
        Assert.Equal(CircuitState.Closed, node.CircuitState);

        Assert.True(breaker.CanExecute(node));
    }

    [Fact]
    public void HalfOpen_FailureReopens()
    {
        var breaker = Create(
            failureThreshold: 1,
            openDurationSeconds: 0,
            halfOpenSuccessThreshold: 3);
        var node = new GpuNode { Name = "n1" };

        breaker.RecordFailure(node);
        Assert.True(breaker.CanExecute(node)); // HalfOpen
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);

        breaker.RecordFailure(node);
        Assert.Equal(CircuitState.Open, node.CircuitState);
    }

    private static CircuitBreakerService Create(
        int failureThreshold = 5,
        int openDurationSeconds = 30,
        int halfOpenSuccessThreshold = 3)
    {
        return new CircuitBreakerService(
            Options.Create(new CircuitBreakerOptions
            {
                FailureThreshold = failureThreshold,
                OpenDurationSeconds = openDurationSeconds,
                HalfOpenSuccessThreshold = halfOpenSuccessThreshold
            }),
            NullLogger<CircuitBreakerService>.Instance);
    }
}
