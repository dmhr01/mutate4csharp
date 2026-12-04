namespace Demo.Services;

public partial class Big
{
    public int Second(int[] items)
    {
        int sum = 0;
        foreach (int item in items)
        {
            if (item > 20 && item < 200)
            {
                sum += item * 3;
            }
            else
            {
                sum -= 2;
            }
        }

        return sum;
    }
}
