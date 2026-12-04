using Demo.Models;

namespace Demo.Services;

public interface IRepo
{
    int Save(Order order);
}
