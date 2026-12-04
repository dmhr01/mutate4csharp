namespace Demo.Services;

public abstract class Handler
{
    public abstract int Handle(int input);

    public int Run(int input)
    {
        return Handle(input) + 1;
    }
}

public class DoubleHandler : Handler
{
    public override int Handle(int input)
    {
        return input * 2;
    }
}
