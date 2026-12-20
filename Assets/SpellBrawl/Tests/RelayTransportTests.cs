using System;
using NUnit.Framework;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;

namespace SpellBrawl.Tests
{
    // Use a loopback address and never schedule a driver update. No service,
    // account, DNS resolution or outbound connection is required.
    public sealed class RelayTransportTests
    {
        static RelayServerData Allocation(bool secure=true,bool webSocket=true)
        {
            var id=new byte[RelayAllocationId.k_Length];
            id[0]=1;
            var peer=new byte[RelayConnectionData.k_Length];
            return new RelayServerData("127.0.0.1",443,id,peer,peer,new byte[RelayHMACKey.k_Length],secure,webSocket);
        }

        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(false,false)]
        public void BothRolesRejectNonWssAllocations(bool secure,bool webSocket)
        {
            var relay=Allocation(secure,webSocket);
            Assert.Throws<ArgumentException>(()=>new UnityRoomHost(body=>body,ref relay));
            Assert.Throws<ArgumentException>(()=>new UnityRoomTransport(ref relay));
        }

        [Test]
        public void RejectsUnassignedRelayIdBeforeCreatingTheNetworkDriver()
        {
            var relay=Allocation();
            relay.AllocationId=default;
            Assert.Throws<ArgumentException>(()=>RoomWire.Create(out _,ref relay));
        }

        [Test]
        public void RelayUsesItsOwnWebSocketPathAndAllocation()
        {
            var relay=Allocation();
            using var driver=RoomWire.Create(out var pipeline,ref relay);
            var settings=driver.CurrentSettings;
            Assert.AreEqual("/",settings.GetWebSocketParameters().Path.ToString());
            Assert.AreEqual(relay.AllocationId,settings.GetRelayParameters().ServerData.AllocationId);
            Assert.AreEqual(RelayConnectionStatus.NotEstablished,driver.GetRelayConnectionStatus());
            Assert.AreNotEqual(default(NetworkPipeline),pipeline);
        }

        [Test]
        public void HostWaitsForRelayAcknowledgementBeforeAdvertising()
        {
            var relay=Allocation();
            using var host=new UnityRoomHost(body=>body,ref relay);
            Assert.IsFalse(host.Bound);
            Assert.IsFalse(host.Failed);
            Assert.AreEqual(0,host.Port);
            host.Dispose();
            Assert.IsFalse(host.Bound);
        }

        [Test]
        public void CancellingAnUnconnectedGuestCompletesQueuedRequests()
        {
            var relay=Allocation();
            using var guest=new UnityRoomTransport(ref relay);
            using var request=guest.Send("join",0);
            Assert.IsFalse(guest.Connected);
            Assert.IsFalse(guest.Failed);
            Assert.IsFalse(request.Done);
            guest.Dispose();
            Assert.IsTrue(guest.Failed);
            Assert.IsTrue(request.Done);
            Assert.IsNull(request.Response);
        }

        [Test]
        public void DedicatedHostRemainsAvailableWithoutRelay()
        {
            using var host=new UnityRoomHost(body=>body,0);
            Assert.IsTrue(host.Bound);
            Assert.IsFalse(host.Failed);
            Assert.Greater(host.Port,0);
            host.Dispose();
            Assert.IsFalse(host.Bound);
        }
    }
}
