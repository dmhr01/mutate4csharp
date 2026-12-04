namespace Demo.Models;

public class Order
{
    private readonly List<int> _amounts = [];

    public Status State { get; set; }

    public int Add(int amount)
    {
        _amounts.Add(amount);
        return _amounts.Count;
    }

    public int Add(int amount, int times)
    {
        int count = 0;
        for (int i = 0; i < times; i++)
        {
            count = Add(amount);
        }

        return count;
    }

    public int Total
    {
        get
        {
            int sum = 0;
            foreach (int amount in _amounts)
            {
                sum += amount;
            }

            return sum;
        }
    }

    public bool IsLarge(int limit)
    {
        return Total > limit && _amounts.Count > 1;
    }

    public int Unused(int x)
    {
        if (x == 0)
        {
            return 1;
        }

        return x;
    }

    public class Line
    {
        public string Describe(int n)
        {
            return n == 0 ? "empty" : "some";
        }
    }
}
