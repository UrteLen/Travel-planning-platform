namespace TravelPlanner.Service;

public interface ILoginAttemptTracker
{
    bool TryReserveAttempt(string key);

    void Reset(string key);
}
