public static class Util
{
    public static int Clamp(int value, int low, int high)
    {
        if (value < low)
        {
            return low;
        }

        if (value > high)
        {
            return high;
        }

        return value;
    }
}
