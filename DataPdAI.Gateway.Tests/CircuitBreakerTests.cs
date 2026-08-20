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
    public void HalfOpenThenClosesAfterSuccessThreshold()
    {
        var breaker = Create(
            failureThreshold: 1,
            openDurationSeconds: 0,
            halfOpenSuccessThreshold: 2);
        var node = new GpuNode { Name = "n1" };

        breaker.RecordFailure(node);
        Assert.Equal(CircuitState.Open, node.CircuitState);

        Assert.True(breaker.CanExecute(node));
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);

        breaker.RecordSuccess(node);
        Assert.Equal(CircuitState.HalfOpen, node.CircuitState);
        breaker.RecordSuccess(node);
        Assert.Equal(CircuitState.Closed, node.CircuitState);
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
