using System;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Relay;
using UnityEngine;

namespace SpellBrawl
{
    public sealed partial class RoomClient
    {
        // Only the creator runs the room simulation. Its own requests stay
        // local, while guests reach the same server through Unity Transport.
        sealed class HostReply : IRequest
        {
            public HostReply(string response) { Response=response; }
            public bool Done => true;
            public string Response { get; }
            public void Dispose() { }
        }

        readonly bool relay;
        UnityArenaServer arena;
        UnityRoomHost relayHost;
        Task<(string code,RelayServerData data)> allocation;
        double relayDeadline;
        bool creating;

        void ConnectRelay(bool create)
        {
            creating=create;
            if (!create && !RelayPlay.IsCode(seat.code))
            {
                Close("error.relayCode","Проверьте код комнаты Unity Relay.");
                return;
            }
            relayDeadline=Time.realtimeSinceStartupAsDouble+40;
            allocation=RelayAllocation.OpenAsync(create ? null : seat.code);
        }

        bool UpdateRelay()
        {
            try
            {
                if (allocation!=null)
                {
                    if (!allocation.IsCompleted)
                    {
                        if (Time.realtimeSinceStartupAsDouble>=relayDeadline) RelayError();
                        return false;
                    }
                    var result=allocation.GetAwaiter().GetResult();
                    allocation=null;
                    if (creating)
                    {
                        seat.code=result.code;
                        arena=new UnityArenaServer(directory:"",relayCode:seat.code);
                        relayHost=new UnityRoomHost(arena.ExchangeGuest,ref result.data);
                        relayDeadline=Time.realtimeSinceStartupAsDouble+15;
                    }
                    else transport=new UnityRoomTransport(ref result.data);
                }
                if (relayHost==null) return transport!=null;
                relayHost.Update();
                if (relayHost.Bound)
                {
                    relayDeadline=Time.realtimeSinceStartupAsDouble+15;
                    return true;
                }
                if (relayHost.Failed || Time.realtimeSinceStartupAsDouble>=relayDeadline) RelayError();
            }
            catch (RelayServiceException e) when (e.Reason is RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.AllocationNotFound)
            {
                Close("error.relayCode","Комната Unity Relay не найдена или уже закрыта.");
            }
            catch (Exception e)
            {
                // Allocation objects and service responses may contain credentials.
                Debug.LogWarning("Unity Relay: "+(e is RelayServiceException service ? service.Reason.ToString() : e.GetType().Name));
                RelayError();
            }
            return false;
        }

        void ReconnectRelay()
        {
            CancelFlights();
            transport?.Dispose();
            transport=null;
            if (command?.t=="leave") { Close(); return; }
            if (Id==null || ++failures>2) { RelayError(); return; }
            ConnectRelay(false);
        }

        void RelayError() => Close("error.relay","Не удалось подключиться к Unity Relay.",false);

        void ReleaseRelay()
        {
            allocation=null;
            relayHost?.Dispose();
            relayHost=null;
            arena?.Dispose();
            arena=null;
        }
    }
}
