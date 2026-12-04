namespace Demo.Models;

public class Box<T>
{
    private T? _value;

    public bool HasValue { get; private set; }

    public void Set(T value)
    {
        _value = value;
        HasValue = true;
    }

    public T? Get()
    {
        return _value;
    }
}

public class Outer<T>
{
    public class Inner<U>
    {
        public string Echo(T first, U second)
        {
            return first + "/" + second;
        }
    }
}
