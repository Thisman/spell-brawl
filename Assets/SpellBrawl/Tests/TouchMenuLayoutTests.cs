using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    [TestFixture(480,270)]
    [TestFixture(568,320)]
    [TestFixture(667,375)]
    [TestFixture(750,369)]
    [TestFixture(844,390)]
    [TestFixture(1024,768)]
    public sealed class TouchMenuLayoutTests
    {
        readonly float width, height, size, scale;
        readonly Rect navigation;

        public TouchMenuLayoutTests(int w,int h)
        {
            scale = LocalUi.DisplayScale(w,h);
            width = w/scale;
            height = h/scale;
            size = LocalUi.TouchTarget(w,h);
            navigation = new LocalUi.NavigationLayout(width,false,size).Bounds;
        }

        void Check(List<Rect> controls)
        {
            for (int i=0;i<controls.Count;++i)
            {
                var box = controls[i];
                Assert.That(box.xMin,Is.GreaterThanOrEqualTo(0));
                Assert.That(box.yMin,Is.GreaterThanOrEqualTo(0));
                Assert.That(box.xMax,Is.LessThanOrEqualTo(width));
                Assert.That(box.yMax,Is.LessThanOrEqualTo(height));
                Assert.That(Mathf.Min(box.width,box.height)*scale,Is.GreaterThanOrEqualTo(47.99f),box.ToString());
                for (int j=0;j<i;++j)
                {
                    var other = controls[j];
                    float x = Mathf.Max(box.x-other.xMax,other.x-box.xMax);
                    float y = Mathf.Max(box.y-other.yMax,other.y-box.yMax);
                    // Five rows of 48 + four gaps of 8 need at least 272 px before margins.
                    Assert.That(Mathf.Max(x,y)*scale,Is.GreaterThanOrEqualTo(height*scale<319 ? 3f : 7.99f),
                        box+" vs "+other);
                }
            }
        }

        [TestCase(true,true)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(false,false)]
        public void LobbyFitsAllSeatsAndControls(bool teams,bool direct)
        {
            var lobby = new TouchLobbyLayout(width,height,size,teams,direct);
            var controls = new List<Rect> { navigation,lobby.Share,lobby.Code,lobby.Mode(0),lobby.Mode(1),
                lobby.Fill,lobby.Leave,lobby.Start };
            if (teams) { controls.Add(lobby.Team(0)); controls.Add(lobby.Team(1)); }
            if (direct) controls.Add(lobby.Direct);
            Check(controls);
            for (int col=0;col<2;col++)
            for (int row=0;row<5;row++)
            {
                var seat = lobby.Seat(col,row);
                Assert.That(seat.height,Is.GreaterThanOrEqualTo(30));
                Assert.That(seat.yMax,Is.LessThan(lobby.Panel.yMax));
                foreach (var button in controls) Assert.IsFalse(seat.Overlaps(button));
            }
        }

        [TestCase(3)]
        [TestCase(4)]
        public void AllSettingsRowsFitWithoutScrolling(int count)
        {
            var settings = new TouchSettingsLayout(width,height,size);
            var buttons = new List<Rect> { settings.Close,settings.Done,settings.Tab(0),settings.Tab(1),settings.Tab(2) };
            for (int i=0;i<count;++i) buttons.Add(settings.Row(i,count));
            Check(buttons);
        }

        [Test]
        public void ResultsKeepBothActionsClearOfScoresAndNavigation()
        {
            var results = new TouchResultsLayout(width,height,size);
            Check(new List<Rect> { navigation,results.Scores,results.Summary,results.Action,results.Back });
            Assert.Greater(results.Summary.height,176);
            Assert.Greater(results.Scores.height,11*48+32);
        }

        [Test]
        public void JoinFieldFitsTwelveCharactersAndClearsLanguageButton()
        {
            var join = new TouchDialogLayout(width,height,size,true);
            Assert.That(join.Field.width,Is.GreaterThanOrEqualTo(12*42));
            Assert.That(join.Panel.y,Is.GreaterThan(navigation.yMax));
            Assert.That(join.Panel.yMax,Is.LessThan(height));
            Check(new List<Rect> { navigation,join.Close,join.Field,join.Action });
        }

        [Test]
        public void PreviewDragAreaIsSeparateFromOutfitButtons()
        {
            var outfit = new TouchOutfitLayout(width,height,size);
            var buttons = new List<Rect> { navigation,outfit.Close(navigation),outfit.Cancel,outfit.Save,
                outfit.TurnLeft,outfit.Turn,outfit.TurnRight };
            for (int col=0;col<6;col++) buttons.Add(outfit.Swatch(col));
            Assert.Less(outfit.Palette.yMax,outfit.Row(0).y);
            for (int slot=0;slot<3;slot++)
            for (int col=0;col<6;col++) buttons.Add(outfit.Item(slot,col));
            Check(buttons);
            foreach (var button in buttons) Assert.IsFalse(button.Overlaps(outfit.Preview));
        }
    }
}
