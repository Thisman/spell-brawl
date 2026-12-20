using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.TLS;
using Unity.Networking.Transport.Utilities;

namespace SpellBrawl
{
    // One ordered UTP stream per participant. Each fragment identifies its request,
    // total UTF-8 byte count and offset. Id 0 is reserved for pushed player inputs.
    internal sealed class RoomWire
    {
        internal const int MaxSnapshot=2*1024*1024, MaxRequest=64*1024;
        const int Chunk=1152, Header=12;
        readonly Queue<Message> outgoing=new Queue<Message>();
        readonly NetworkConnection connection;
        readonly int limit;
        Message incoming;
        int queued;

        sealed class Message
        {
            public int id,offset;
            public byte[] bytes;
        }

        public RoomWire(NetworkConnection connection,int limit)
        {
            this.connection=connection;
            this.limit=limit;
        }

        public static NetworkDriver Create(out NetworkPipeline pipeline,string secureHost=null)
        {
            var settings=new NetworkSettings(Allocator.Temp);
            try
            {
                settings.WithWebSocketParameters("/ws");
                if (secureHost!=null) settings.WithSecureClientParameters(secureHost);
                return CreateDriver(out pipeline,ref settings,5);
            }
            finally { settings.Dispose(); }
        }

        public static NetworkDriver Create(out NetworkPipeline pipeline,ref RelayServerData relay)
        {
            if (relay.IsSecure!=1 || relay.IsWebSocket!=1 || relay.Endpoint==default ||
                relay.Endpoint.Port==0 || relay.AllocationId==default)
                throw new ArgumentException("Expected a valid Unity Relay WSS allocation.",nameof(relay));

            var settings=new NetworkSettings(Allocator.Temp);
            try
            {
                // UTP uses the Relay hostname for TLS and the service's default
                // WebSocket path. The dedicated server's /ws route does not apply.
                settings.WithRelayParameters(ref relay);
                return CreateDriver(out pipeline,ref settings,20);
            }
            finally { settings.Dispose(); }
        }

        static NetworkDriver CreateDriver(out NetworkPipeline pipeline,ref NetworkSettings settings,int attempts)
        {
            settings.WithNetworkConfigParameters(connectTimeoutMS:400,maxConnectAttempts:attempts,
                receiveQueueCapacity:512,sendQueueCapacity:512);
            settings.WithReliableStageParameters(windowSize:64);
            var driver=NetworkDriver.Create(new WebSocketNetworkInterface(),settings);
            try
            {
                pipeline=driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
                return driver;
            }
            catch { driver.Dispose(); throw; }
        }

        public bool Queue(int id,string body)
        {
            if (string.IsNullOrEmpty(body) || outgoing.Count>=128) return false;
            int length=Encoding.UTF8.GetByteCount(body);
            if (length>MaxSnapshot || queued+length>2*MaxSnapshot) return false;
            outgoing.Enqueue(new Message {id=id,bytes=Encoding.UTF8.GetBytes(body)});
            queued+=length;
            return true;
        }

        public void Flush(ref NetworkDriver driver,NetworkPipeline pipeline)
        {
            if (outgoing.Count==0) return;
            using var scratch=new NativeArray<byte>(Chunk,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            for (int i=0;i<32 && outgoing.Count!=0;i++)
            {
                var item=outgoing.Peek();
                int count=Math.Min(Chunk,item.bytes.Length-item.offset);
                if (driver.BeginSend(pipeline,connection,out var writer,Header+count)!=0) return;
                writer.WriteInt(item.id);
                writer.WriteInt(item.bytes.Length);
                writer.WriteInt(item.offset);
                NativeArray<byte>.Copy(item.bytes,item.offset,scratch,0,count);
                writer.WriteBytes(scratch.GetSubArray(0,count));
                if (driver.EndSend(writer)<0) return; // A full reliable window is retried next update.
                item.offset+=count;
                if (item.offset==item.bytes.Length)
                {
                    outgoing.Dequeue();
                    queued-=item.bytes.Length;
                }
            }
        }

        public bool Read(DataStreamReader reader,Action<int,string> receive)
        {
            int length=reader.Length-Header;
            if (length<=0 || length>Chunk) return false;
            int id=reader.ReadInt(), total=reader.ReadInt(), offset=reader.ReadInt();
            if (id<0 || total<=0 || total>(id==0 ? 12000 : limit) || offset<0 || offset>total-length) return false;
            if (incoming==null)
            {
                if (offset!=0) return false;
                incoming=new Message {id=id,bytes=new byte[total]};
            }
            if (id!=incoming.id || total!=incoming.bytes.Length || offset!=incoming.offset) return false;
            using var part=new NativeArray<byte>(length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            reader.ReadBytes(part);
            NativeArray<byte>.Copy(part,0,incoming.bytes,offset,length);
            incoming.offset+=length;
            if (incoming.offset==total)
            {
                string body=Encoding.UTF8.GetString(incoming.bytes);
                incoming=null;
                receive(id,body);
            }
            return true;
        }
    }
}
