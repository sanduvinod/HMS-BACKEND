using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using HMS.Application.Security;

namespace HMS.API.Hubs;

[Authorize]
public class QueueHub : Hub
{
    private readonly RequestAccess _access;
    private readonly HubConnectionRegistry _registry;

    public QueueHub(RequestAccess access, HubConnectionRegistry registry)
    {
        _access = access;
        _registry = registry;
    }

    public static string GroupFor(Guid hospitalId) => $"hospital_{hospitalId:N}";

    public override async Task OnConnectedAsync()
    {
        var snapshot = _access.Current ?? throw new HubException("Not signed in.");
        if (snapshot.HospitalId is not Guid hospitalId)
            throw new HubException("Live updates are available to hospital accounts only.");

        _registry.Add(Context, snapshot.UserId, hospitalId);
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(hospitalId));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _registry.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
