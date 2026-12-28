using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class MetricaReportTests
    {
        readonly List<string> goals=new List<string>();
        readonly JObject results=new JObject();

        [SetUp]
        public void Reset()
        {
            goals.Clear();
            results.RemoveAll();
        }

        void Send(string goal,JObject data)
        {
            if (goal!=null) goals.Add(goal);
            if (data==null) { Assert.AreEqual("sb_win",goal); return; }
            string json=data.ToString(Formatting.None);
            Assert.LessOrEqual(Uri.EscapeDataString(json).Length,1500);
            StringAssert.DoesNotContain("private",json);
            var group=data.Properties().Single();
            var rows=(JObject)group.Value;
            Assert.IsTrue(rows.HasValues);
            if (results[group.Name]==null) results[group.Name]=new JObject();
            foreach (var row in rows.Properties())
                ((JObject)results[group.Name]).Add(row.Name,row.Value); // Reject duplicate samples.
        }

        [Test]
        public void PicksAndRoundStartUseCatalogueNamesAndSplitLongReports()
        {
            MetricaReport.Pick(new DraftChoice { card="private",step=1,offers=new[]{"ray"} },Send);
            MetricaReport.Pick(new DraftChoice { card="dash",step=1,seconds=1.5,
                offers=new[]{"dash","blink","private"} },Send);
            var report=new RoundReport { goal="sb_round_start",mode="ffa",map="ruins",humans=2,bots=8,
                picks=new[]{"dash","solar","boots","private"},phase="private",
                offers=Cards.All.Take(Cards.ItemStart).OrderByDescending(c=>c.nameRu.Length)
                    .Take(19).Select(c=>c.id).ToList() };
            report.offers.Add(report.offers[0]);
            report.offers.Add("boots");
            MetricaReport.Round(report,true,"1.2.3",Send);
            CollectionAssert.AreEqual(new[]{"sb_pick","sb_round_start"},goals);
            Assert.AreEqual("Локтями! · Скачок",(string)results["Выбор карты"]["Варианты"]);
            Assert.AreEqual("Локтями!",(string)results["Выбор карты"]["Карта"]);
            Assert.AreEqual("Руины",(string)results["Матч"]["Карта"]);
            Assert.AreEqual("Каждый сам за себя",(string)results["Матч"]["Режим"]);
            Assert.AreEqual("С друзьями",(string)results["Матч"]["Игра"]);
            Assert.AreEqual("1.2.3",(string)results["Матч"]["Версия"]);
            Assert.AreEqual(19,((JObject)results["Выпало"]).Count);
            Assert.AreEqual(2,(int)results["Выпало"][Cards.Get(report.offers[0]).nameRu]);
            Assert.AreEqual(1,(int)results["Выпало предметов"]["Сапоги-скороходы"]);
            Assert.AreEqual(2,((JObject)results["Выбрано"]).Count);
            Assert.AreEqual(1,(int)results["Выбрано предметов"]["Сапоги-скороходы"]);
        }

        [TestCase("win",100)]
        [TestCase("loss",0)]
        [TestCase("draw",0)]
        public void EndSendsBattleAndWinRatesOnce(string outcome,int percent)
        {
            var report=new RoundReport { goal="sb_round_end",outcome=outcome,humans=2,
                samples=2,ping=82,directSamples=1,directPing=20,damage=12.56,
                picks=new[]{"boots","dash"},
                skills={ new SkillTotals { card="dash",damage=12.56,casts=2 },
                    new SkillTotals { card="boots" },new SkillTotals { card="private" } } };
            MetricaReport.Round(report,true,"1.2.3",Send);
            if (outcome=="win")
            {
                report.goal="sb_win";
                MetricaReport.Round(report,true,"1.2.3",Send);
            }
            CollectionAssert.AreEqual(outcome=="win" ? new[]{"sb_round_end","sb_win"} : new[]{"sb_round_end"},goals);
            Assert.AreEqual(82,(int)results["Соединение"]["Сервер, мс"]);
            Assert.AreEqual(20,(int)results["Соединение"]["Напрямую, мс"]);
            Assert.AreEqual(12.6,(double)results["Бой"]["Урон"]);
            Assert.AreEqual(12.6,(double)results["Урон способностей"]["Локтями!"]);
            Assert.IsNull(results["Применения"]["Сапоги-скороходы"]);
            Assert.AreEqual(percent,(int)results["Победы с картой, %"]["Локтями!"]);
            Assert.AreEqual(percent,(int)results["Победы с предметом, %"]["Сапоги-скороходы"]);
            Assert.AreEqual(percent,(int)results["Победы со сборкой, %"]["Локтями! · Сапоги-скороходы"]);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EarlyExitReportsOnlyTheCurrentStage(bool played)
        {
            var report=new RoundReport { goal="private",solo=true,offers={"ray"},fps=50 };
            MetricaReport.Round(report,played,"1.2.3",Send);
            report.goal="sb_exit";
            MetricaReport.Round(report,played,"1.2.3",Send);
            CollectionAssert.AreEqual(new[]{"sb_exit"},goals);
            Assert.AreEqual(played ? "Бой" : "Выбор карт",(string)results["Итог"]["Этап"]);
            Assert.AreEqual(played,results["Бой"]!=null);
            Assert.AreEqual(played,results["Соединение"]!=null);
            Assert.AreEqual(!played,results["Выпало"]!=null);
            Assert.IsNull(results["Победы с картой, %"]);
        }
    }
}
