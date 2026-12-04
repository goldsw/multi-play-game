using System.Threading.Tasks;

namespace MushroomSurvival
{
    public interface ISessionConnector
    {
        Task<string> CreateAsync();
        Task JoinAsync(string code);
        Task LeaveAsync();
        // Host only: whether others can still join the room. Closed during a match.
        Task SetJoinableAsync(bool joinable);
    }
}
