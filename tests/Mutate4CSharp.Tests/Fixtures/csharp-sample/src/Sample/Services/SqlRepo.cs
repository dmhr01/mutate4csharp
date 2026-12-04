using System.Text;
using Demo.Models;

namespace Demo.Services;

public class SqlRepo : IRepo
{
    public int Save(Order order)
    {
        StringBuilder builder = new();
        builder.Append(order.Total);
        return builder.Length;
    }
}
