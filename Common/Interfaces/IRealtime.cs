using System;
using System.Threading.Tasks;

namespace HMS.Application.Common.Interfaces;

public interface IRealtimeNotifier
{
    Task PublishAsync(Guid hospitalId, string eventName, object payload);
}

public interface IAccessChangeNotifier
{
    void AccessChanged(Guid? hospitalId);
}
