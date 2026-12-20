using System.Security.Cryptography;
using System.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using System.Text.RegularExpressions;

namespace SpellBrawl.Server
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    static class Messages
    {
        static readonly Dictionary<string,string> Text = new()
        {
            ["error.expired"]="Сессия истекла",
            ["error.unavailable"]="Сервер недоступен. Попробуйте ещё раз.",
            ["error.roomClosed"]="Комната закрыта или время входа истекло.",
            ["error.credentials"]="Неверные данные входа",
            ["error.roomCode"]="Проверьте код комнаты",
            ["error.roomMissing"]="Комната не найдена. Проверьте код.",
            ["error.createRoom"]="Не удалось создать комнату. Попробуйте ещё раз.",
            ["error.alreadyJoined"]="Этот игрок уже в комнате",
            ["error.battleStarted"]="Бой уже начался. Дождитесь следующего раунда.",
            ["error.roomFull"]="В комнате уже 10 игроков",
            ["error.nameRequired"]="Введите имя мага",
            ["error.rejoin"]="Сессия истекла. Зайдите в комнату заново.",
            ["error.hostOnly"]="Управлять комнатой может только хост",
            ["error.switchTeam"]="Сейчас нельзя сменить команду",
            ["error.teamFull"]="Команда уже полная",
            ["error.lobbyOnly"]="Настройки доступны только в лобби",
            ["error.mode"]="Неизвестный режим",
            ["error.bots"]="Некорректная настройка ботов",
            ["error.map"]="Сейчас доступна только Арена",
            ["error.roundStarted"]="Раунд уже начался",
            ["error.teamsIncomplete"]="Для 5 на 5 нужно 10 игроков. Можно добавить ботов.",
            ["error.needPlayers"]="Нужен ещё хотя бы один игрок. Можно добавить ботов.",
            ["error.pick"]="Выберите одну из текущих карт",
            ["error.roundInProgress"]="Раунд ещё не завершён",
            ["error.command"]="Неизвестная команда",
            ["error.json"]="Ожидается JSON",
            ["error.origin"]="Недопустимый источник",
            ["error.requestSize"]="Слишком большой запрос",
            ["error.request"]="Ошибка запроса",
            ["error.notFound"]="Не найдено",
        };

        public static object Error(string key,bool expired=false) => new
        {
            messageKey=key, error=Text.TryGetValue(key,out string value) ? value : Text["error.request"], expired
        };
    }

    sealed class Rule : Exception
    {
        public readonly bool Expired;
        public Rule(string key,bool expired=false) : base(key) { Expired=expired; }
    }

    public static class ServerJson
    {
        public static JToken Field(this JToken value,string key) => (value as JObject)?[key];

        public static string Str(this JToken value,string key)
        {
            var item=value.Field(key);
            return item?.Type==JTokenType.String ? (string)item : null;
        }

        public static bool Flag(this JToken value,string key,bool fallback=false)
        {
            var item=value.Field(key);
            return item?.Type==JTokenType.Boolean ? (bool)item : fallback;
        }

        public static IEnumerable<JToken> Items(this JToken value,string key)
            => value.Field(key) is JArray list ? list : Enumerable.Empty<JToken>();

        public static double Number(this JToken value,string key,double fallback=0)
        {
            var item=value.Field(key);
            if (item?.Type is not (JTokenType.Integer or JTokenType.Float)) return fallback;
            double number=(double)item;
            return double.IsNaN(number) || double.IsInfinity(number) ? fallback : number;
        }

        public static int Integer(this JToken value,string key,int fallback=0)
        {
            double n=value.Number(key,fallback);
            return n is >=int.MinValue and <=int.MaxValue && n==Math.Truncate(n) ? (int)n : fallback;
        }

        public static long Cursor(this JToken value,string key="cursor")
        {
            double n=value.Number(key);
            return n is >0 and <=9007199254740991 && n==Math.Truncate(n) ? (long)n : 0;
        }
    }

    static class Protocol
    {
        public static string Serialize(object value) => JsonConvert.SerializeObject(value,Formatting.None);

        public static JObject Parse(string text)
        {
            using var reader=new JsonTextReader(new System.IO.StringReader(text))
            {
                DateParseHandling=DateParseHandling.None, MaxDepth=32
            };
            var message=JObject.Load(reader,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new Rule("error.json");
            return message;
        }

        public static bool Code(string code) => code!=null && Regex.IsMatch(code,@"\A[A-Z2-9]{5}\z");
        public static (string id,string code) Credentials(JToken m,string relayCode=null)
        {
            const string alphabet="ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var key=m.Str("key");
            if (key==null || !Regex.IsMatch(key,@"\A[a-f0-9]{64}\z")) throw new Rule("error.credentials",true);
            using var sha=SHA256.Create();
            var hash=sha.ComputeHash(Encoding.UTF8.GetBytes(key));
            string id=BitConverter.ToString(hash,0,12).Replace("-","").ToLowerInvariant();
            if (relayCode!=null)
            {
                if (m.Str("code")!=relayCode) throw new Rule("error.roomCode",m.Str("t")=="resume");
                return (id,relayCode);
            }
            string code=m.Str("t")=="create"
                ? new string(hash.Skip(12).Take(5).Select(b=>alphabet[b%32]).ToArray())
                : m.Str("code")?.Trim().ToUpperInvariant();
            if (!Code(code)) throw new Rule("error.roomCode",m.Str("t")=="resume");
            return (id,code);
        }
    }

    sealed class Controls
    {
        public long cursor,n,tapCursor;
        public double tapX,tapZ;
        public MatchInput move;
        public MatchInput[] actions=Array.Empty<MatchInput>();
        public static Controls Read(JToken message)
        {
            static double Axis(JToken obj,string key) => Math.Clamp(obj.Number(key),-1,1);
            static MatchInput Sanitize(JToken obj,bool action)
            {
                if (obj is not JObject) return null;
                return new MatchInput
                {
                    x=Axis(obj,"x"),z=Axis(obj,"z"),ax=Axis(obj,"ax"),az=Axis(obj,"az"),
                    d=Math.Clamp(obj.Number("d",11),1,36),
                    cast=action ? Math.Clamp(obj.Integer("cast",-1),-1,4) : -1,
                    seq=action ? Math.Max(0,obj.Integer("seq")) : 0,
                    jump=action && obj.Flag("jump")
                };
            }
            var move=message.Field("move");
            var tap=move.Field("tap");
            return new Controls
            {
                cursor=message.Cursor(),n=message.Cursor("n"),move=Sanitize(move,false),
                tapCursor=tap.Cursor()<message.Cursor() ? tap.Cursor() : 0,
                tapX=Axis(tap,"x"),tapZ=Axis(tap,"z"),
                actions=message.Items("actions").TakeLast(10).Select(e=>Sanitize(e,true)).Where(x=>x!=null).ToArray()
            };
        }
    }
}
