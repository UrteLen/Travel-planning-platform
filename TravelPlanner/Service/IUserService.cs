using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface IUserService
{
    Task<User> RegisterAsync(string email, string displayName, string password);

    Task<User> LoginAsync(string email, string password, string clientAddress);
}
