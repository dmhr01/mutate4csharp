namespace Demo.Models;

public class PriorityOrder : Order
{
    public int Rank { get; set; }

    public int Boost()
    {
        return Add(1) + Rank;
    }
}
