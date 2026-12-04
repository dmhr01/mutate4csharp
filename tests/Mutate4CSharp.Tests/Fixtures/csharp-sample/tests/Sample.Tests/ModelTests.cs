using Demo.Models;

namespace Sample.Tests;

public class ModelTests
{
    [Fact]
    public void AddReturnsRunningCount()
    {
        Order order = new();

        Assert.Equal(1, order.Add(5));
        Assert.Equal(2, order.Add(7));
    }

    [Fact]
    public void AddRepeatedly()
    {
        Order order = new();

        Assert.Equal(3, order.Add(4, 3));
        Assert.Equal(0, new Order().Add(4, 0));
    }

    [Fact]
    public void TotalSumsAmounts()
    {
        Order order = new();
        order.Add(2);
        order.Add(3);

        Assert.Equal(5, order.Total);
    }

    [Fact]
    public void IsLargeNeedsTotalAndCount()
    {
        Order order = new();
        order.Add(10);
        order.Add(10);

        Assert.True(order.IsLarge(5));
        Assert.False(order.IsLarge(20));
        Assert.False(new Order().IsLarge(0));
    }

    [Fact]
    public void LineDescribes()
    {
        Order.Line line = new();

        Assert.Equal("empty", line.Describe(0));
        Assert.Equal("some", line.Describe(2));
    }

    [Fact]
    public void PriorityOrderBoosts()
    {
        PriorityOrder order = new() { Rank = 4 };

        Assert.Equal(5, order.Boost());
    }

    [Fact]
    public void BoxStoresValue()
    {
        Box<string> box = new();
        Assert.False(box.HasValue);

        box.Set("a");

        Assert.True(box.HasValue);
        Assert.Equal("a", box.Get());
    }

    [Fact]
    public void NestedGenericEchoes()
    {
        Outer<int>.Inner<string> inner = new();

        Assert.Equal("1/x", inner.Echo(1, "x"));
    }
}
