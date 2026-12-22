using System;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace SpellBrawl
{
    // Statistics consume confirmed frames, independently from prediction and rendering.
    public sealed partial class LocalGame
    {
        const string MetricsKey="spellbrawl.metrics.5";
        RoundMetrics metrics;
        bool enteredLobby,roundStarted,roundEnded;
        int sampledFrames;
        double sampleStart;

        [Serializable] sealed class Goal
        {
            public string goal;
            public string role;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int SpellBrawl_StartMetrica(string version);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void SpellBrawl_MetricaEvent(string goal,string json);

        bool metrica;
        static void SendMetrica(string goal,JObject data) =>
            SpellBrawl_MetricaEvent(goal ?? "",data?.ToString(Newtonsoft.Json.Formatting.None) ?? "");
#endif

        void SendMetric(object value)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (metrica)
            {
                switch (value)
                {
                    case Goal {goal:"sb_room"} room:
                        SendMetrica("sb_room",new JObject { ["Комната"]=new JObject {
                            ["Роль"]=room.role=="host" ? "Хост" : "Гость"
                        }});
                        break;
                    case Goal {goal:"sb_reconnect"}:
                        SendMetrica(null,new JObject { ["Соединение"]=new JObject { ["Переподключение"]="Да" } });
                        break;
                    case Goal {goal:"sb_pvp"}:
                        SendMetrica("sb_pvp",null);
                        break;
                    case DraftChoice pick:
                        MetricaReport.Pick(pick,SendMetrica);
                        break;
                    case RoundReport report:
                        MetricaReport.Round(report,roundStarted,Application.version,SendMetrica);
                        break;
                }
                return;
            }
            if (RelayPlay.Enabled || !Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var address)) return;
            var url = new Uri(address,"/metrics");
            var request = new UnityWebRequest(url,"POST") {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(value))),
                downloadHandler = new DownloadHandlerBuffer(), timeout = 5, redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type","application/json");
            try { request.SendWebRequest().completed += _ => request.Dispose(); }
            catch (InvalidOperationException) { request.Dispose(); }
#endif
        }

        void ReportRoom(SoloRoom room)
        {
            string id=online?.Id ?? "local";
            if(room.phase=="lobby")
            {
                if(!enteredLobby)SendMetric(new Goal{goal="sb_room",role=room.host==id?"host":"guest"});
                enteredLobby=true;
                ResetStatistics();
                return;
            }
            if(room.phase=="connecting")return;
            if(roundEnded && room.phase=="draft")ResetStatistics();
            if(metrics==null)
            {
                if(online!=null)metrics=RoundMetrics.Restore(BrowserSession.Get(MetricsKey));
                if(metrics!=null)
                {
                    enteredLobby=true;
                    roundStarted=metrics.report.phase=="play";
                    SendMetric(new Goal { goal="sb_reconnect",role=room.host==id?"host":"guest" });
                }
                else if(room.phase=="results")return;
                else metrics=new RoundMetrics();
                sampleStart=Now;
                sampledFrames=0;
            }
            var choice=metrics.Room(room,id,online==null,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000d);
            if(choice!=null)SendMetric(choice);
            if(!roundStarted && room.phase=="play")
            {
                if(GameEntry.Testing && online==null)Debug.Log("SB_TEST solo-play");
                roundStarted=true;
                var r=metrics.report;
                r.goal="sb_round_start";
                SendMetric(r);
                if(!r.solo && r.humans>1)SendMetric(new Goal { goal="sb_pvp",role=room.host==id?"host":"guest" });
            }
            if(online!=null && !roundEnded)BrowserSession.Set(MetricsKey,metrics.Save());
        }

        void ReportSample()
        {
            if(metrics==null || roundEnded || !roundStarted)return;
            ++sampledFrames;
            double now=Now,elapsed=now-sampleStart;
            if(elapsed<1)return;
            metrics.Network(online?.ServerPing??0, online?.PeerPing??0,online?.PeerCount??0,online?.PeerTotal??0,sampledFrames/elapsed);
            if(online!=null)BrowserSession.Set(MetricsKey,metrics.Save());
            sampledFrames=0;
            sampleStart=now;
        }

        void ReportFrame(MatchState state)
        {
            if(metrics!=null && !roundEnded && metrics.Frame(state))FinishReport();
        }

        void FinishReport()
        {
            roundEnded=true;
            var report=metrics.Summary();
            report.goal=report.outcome=="left"?"sb_exit":"sb_round_end";
            SendMetric(report);
            if(report.outcome=="win")
            {
                report.goal="sb_win";
                SendMetric(report);
            }
            BrowserSession.Set(MetricsKey,null);
        }

        void ResetStatistics()
        {
            metrics=null;
            roundStarted=roundEnded=false;
            BrowserSession.Set(MetricsKey,null);
        }

        void ReportExit()
        {
            if(metrics!=null && !roundEnded)FinishReport();
            enteredLobby=false;
            ResetStatistics();
        }
    }
}
