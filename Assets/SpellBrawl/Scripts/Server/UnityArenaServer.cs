using System;
using System.IO;
using Newtonsoft.Json;
using SpellBrawl.Server;

namespace SpellBrawl
{
    // The transport supplies JSON requests. A clock and directory can be
    // injected for deterministic tests. An empty directory selects memory only.
    public sealed class UnityArenaServer : IDisposable
    {
        readonly Func<double> clock;
        readonly Store store;
        readonly ArenaApi api;

        public UnityArenaServer(Func<double> clock=null,string directory=null,string relayCode=null,bool backgroundSaves=false)
        {
            if (relayCode!=null && !RelayPlay.IsCode(relayCode))
                throw new ArgumentException("Expected a 6–12 character uppercase Unity Relay code.",nameof(relayCode));
            this.clock=clock ?? ServerClock();
            // Relay allocations belong to this player instance and cannot be restored from disk.
            store=new Store(relayCode!=null ? "" : directory ?? Path.Combine(UnityEngine.Application.persistentDataPath,"SpellBrawlServer"),backgroundSaves);
            api=new ArenaApi(store,relayCode);
        }

        static Func<double> ServerClock()
        {
            // Checkpoints use UTC seconds for restart compatibility. Elapsed
            // time inside a running process must not jump with the wall clock.
            double epoch=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000d;
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            return ()=>epoch+elapsed.Elapsed.TotalSeconds;
        }

        public void Tick() => api.Tick(clock());

        public string Exchange(string json) => Exchange(json,false);

        // Only this entry point is exposed to remote peers on a player-hosted allocation.
        public string ExchangeGuest(string json) => Exchange(json,true);

        string Exchange(string json,bool guest)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) throw new Rule("error.json");
                if (json.Length>65536) throw new Rule("error.requestSize");
                var packet=Protocol.Parse(json);
                if (json.Length>8192 && (guest || packet.Str("t")!="signal")) throw new Rule("error.requestSize");
                return api.Exchange(packet,clock(),guest);
            }
            catch (Rule e) { return Protocol.Serialize(Messages.Error(e.Message,e.Expired)); }
            catch (Exception e) when (e is JsonException || e is FormatException || e is OverflowException)
            {
                return Protocol.Serialize(Messages.Error("error.json"));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Protocol.Serialize(new {retry=true});
            }
        }

        public void Flush() => store.Flush();
        public void Dispose() => store.Dispose();
    }
}
