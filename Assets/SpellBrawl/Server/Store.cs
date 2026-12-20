using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace SpellBrawl.Server
{
    // One writer per server directory. Only committed snapshots are visible to
    // other requests. Lobby changes and picks are durable before replying.
    // Frequent syncs share a bounded checkpoint interval during battle.
    sealed class Store : IDisposable
    {
        readonly object gate = new object();
        readonly string directory, rooms;
        readonly Dictionary<string,Room> current = new Dictionary<string,Room>();
        readonly Dictionary<string,double> savedAt = new Dictionary<string,double>();
        readonly HashSet<string> dirty = new HashSet<string>();
        bool disposed;

        public Store(string directory)
        {
            if (string.IsNullOrEmpty(directory)) return;
            this.directory = directory;
            rooms = Path.Combine(directory,"rooms");
            Directory.CreateDirectory(rooms);
            foreach (var path in Directory.EnumerateFiles(rooms,"*.json*"))
            {
                string name = Path.GetFileName(path);
                if (name.Length < 10) continue;
                string code = name.Substring(0,5);
                if (!Protocol.Code(code) || current.ContainsKey(code)) continue;
                var file = FileFor(code);
                var room = Restore(file,code) ?? Restore(file+".bak",code);
                if (room != null) current.Add(code,room);
            }
        }

        static Room Restore(string path,string code)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var room = JsonConvert.DeserializeObject<Room>(File.ReadAllText(path),new JsonSerializerSettings {
                    TypeNameHandling=TypeNameHandling.None, MetadataPropertyHandling=MetadataPropertyHandling.Ignore,
                    ObjectCreationHandling=ObjectCreationHandling.Replace, DateParseHandling=DateParseHandling.None,
                    MaxDepth=48
                });
                if (room?.code != code || room.rev < 1 || room.players == null || room.players.Count is <1 or >10 ||
                    room.history == null || room.mail == null || room.players.Any(p=>p?.input?.actions==null ||
                        p.picks==null || p.choices==null || p.id==null) || room.Human(room.host)==null) return null;
                if (room.phase is "countdown" or "play") Checkpoint.Decode(room.checkpoint);
                return room;
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException || ex is FormatException ||
                ex is InvalidDataException || ex is ArgumentException || ex is OverflowException)
            {
                return null;
            }
        }

        string FileFor(string code) => Path.Combine(rooms,code+".json");

        void Save(Room room)
        {
            var file = FileFor(room.code);
            string temp = file+".new", backup = file+".bak";
            byte[] data = Encoding.UTF8.GetBytes(Protocol.Serialize(room));
            using (var stream = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                stream.Write(data,0,data.Length);
                stream.Flush(true);
            }
            if (File.Exists(file)) File.Replace(temp,file,backup);
            else File.Move(temp,file);
            savedAt[room.code] = room.touched;
            dirty.Remove(room.code);
        }

        public T Transaction<T>(Func<T> body)
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(UnityArenaServer));
                return body();
            }
        }

        public Room Read(string code) => current.TryGetValue(code,out var room) ? room.Copy() : null;

        public void Write(Room room,bool sync=false)
        {
            if (rooms!=null)
            {
                bool changed = !current.TryGetValue(room.code,out var previous) || previous.phase!=room.phase;
                if (!sync || changed || !savedAt.TryGetValue(room.code,out double at) || room.touched-at>=.5)
                    Save(room);
                else dirty.Add(room.code);
            }
            current[room.code]=room;
        }

        public void Reclaim(double before)
        {
            foreach (var code in current.Values.Where(r=>r.touched<before).Select(r=>r.code).ToArray())
                Delete(code);
        }

        public void Delete(string code)
        {
            if (rooms!=null)
            {
                string file=FileFor(code);
                File.Delete(file+".bak");
                File.Delete(file+".new");
                File.Delete(file);
            }
            current.Remove(code);
            savedAt.Remove(code);
            dirty.Remove(code);
        }

        public void AppendMetric(string json)
        {
            if (rooms==null) return;
            lock (gate)
            {
                string file="stats-"+DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+".jsonl";
                File.AppendAllText(Path.Combine(directory,file),json+"\n",new UTF8Encoding(false));
            }
        }

        public void Flush()
        {
            lock (gate)
                foreach (string code in dirty.ToArray()) Save(current[code]);
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                Flush();
                current.Clear();
                disposed=true;
            }
        }
    }
}
