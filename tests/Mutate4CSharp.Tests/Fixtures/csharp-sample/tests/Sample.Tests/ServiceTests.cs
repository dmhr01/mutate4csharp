using Demo.Models;
using Demo.Services;

namespace Sample.Tests;

public class ServiceTests
{
    [Fact]
    public void SqlRepoSavesLengthOfTotal()
    {
        Order order = new();
        order.Add(123);

        Assert.Equal(3, new SqlRepo().Save(order));
    }

    [Fact]
    public void HandlerRunsTemplate()
    {
        Assert.Equal(7, new DoubleHandler().Run(3));
        Assert.Equal(6, new DoubleHandler().Handle(3));
    }

    [Fact]
    public void BigFirstScoresValues()
    {
        Assert.Equal(22, new Big().First([5, 12, 100]));
    }

    [Fact]
    public void BigSecondScoresItems()
    {
        Assert.Equal(86, new Big().Second([5, 30, 300]));
    }

    [Fact]
    public void ClampStaysInRange()
    {
        Assert.Equal(1, Util.Clamp(0, 1, 5));
        Assert.Equal(5, Util.Clamp(9, 1, 5));
        Assert.Equal(3, Util.Clamp(3, 1, 5));
    }
}
