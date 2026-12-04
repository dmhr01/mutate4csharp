namespace Demo.Services;

public partial class Big
{
    public int First(int[] values)
    {
        int total = 0;
        foreach (int value in values)
        {
            if (value > 10 && value < 100)
            {
                total += value * 2;
            }
            else
            {
                total -= 1;
            }
        }

        return total;
    }
}
