using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class OutfitDocumentTests
    {
        [UnityTest]
        public IEnumerator WardrobeShowsPortraitsNameAndClose()
        {
            using var preview = new LayoutPreview("Frontend/Outfit",980,720);
            yield return preview.Layout();
            var view = preview.Root;
            Assert.AreEqual(OutfitCode.Count+1,view.Query<Button>().ToList().Count);
            Assert.AreEqual(OutfitCode.Count,view.Query<Button>(className:"selection-cell").ToList().Count);
            Assert.AreEqual(48,view.Q("outfit-close").worldBound.height,1);
            Assert.AreEqual(PickingMode.Ignore,view.Q<Label>("outfit-name").pickingMode);
            Assert.IsNotNull(view.Q("outfit-preview"));
            var portraits = view.Q("characters");
            Assert.AreEqual(1,portraits.Query(className:"chosen").ToList().Count);
            for (int i = 1; i <= OutfitCode.Count; i++)
            {
                var cell = portraits.Q("character-"+i);
                var button = cell.Q<Button>();
                var template = button.GetFirstAncestorOfType<TemplateContainer>().templateSource;
                Assert.AreEqual("Assets/SpellBrawl/UI/Components/SelectionCell.uxml",AssetDatabase.GetAssetPath(template));
                Assert.AreEqual(PickingMode.Ignore,button.Q(className:"cell-frame").pickingMode);
                Assert.AreEqual(DisplayStyle.None,button.Q("caption").resolvedStyle.display);
                var icon = OutfitEditor.Portrait(i);
                Assert.AreEqual(Icons.Menu(icon),button.Q("icon").style.backgroundImage.value.texture);
                Assert.AreEqual(i == 1,cell.ClassListContains("chosen"));
            }
            foreach (var removed in new[]{"palette","hat","cloak","staff","outfit-save","outfit-cancel","outfit-turns"})
                Assert.IsNull(view.Q(removed),removed);
        }

        [UnityTest]
        public IEnumerator WardrobeAndGalleryKeepPortraitsClearOfOtherControls()
        {
            foreach (string screen in new[] {"Wardrobe","Galleries/Customization"})
            foreach (int width in new[] {980,1280,1600})
            {
                using var preview = new LayoutPreview(screen,width,720);
                yield return preview.Layout();
                var root = preview.Root;
                var scroll = root.Q<ScrollView>("portrait-scroll").worldBound;
                var drag = root.Q("outfit-preview").worldBound;
                Assert.Less(scroll.xMax,drag.xMin,screen);
                var cells = root.Query<Button>(className:"selection-cell").ToList();
                Assert.AreEqual(OutfitCode.Count,cells.Count);
                var first = cells[0].worldBound;
                int columns = UnityEngine.Mathf.FloorToInt(root.Q("characters").worldBound.width/60);
                Assert.That(columns,Is.InRange(5,cells.Count-1),screen);
                Assert.AreEqual(root.worldBound.xMin+38,first.xMin,1,screen);
                Assert.AreEqual(scroll.yMin,first.yMin,1,screen);
                for (int i=0;i<cells.Count;i++)
                {
                    var button = cells[i];
                    var bounds = button.worldBound;
                    Assert.AreSame(root.Q("character-"+(i+1)).Q<Button>(),button,screen);
                    Assert.AreEqual(first.yMin+i/columns*60,bounds.yMin,1,screen);
                    Assert.AreEqual(first.xMin+i%columns*60,bounds.xMin,1,screen);
                    Assert.LessOrEqual(bounds.xMax,scroll.xMax,screen);
                    Assert.LessOrEqual(bounds.yMax,scroll.yMax,screen);
                    Assert.AreEqual(48,bounds.width,1,screen);
                    Assert.AreEqual(48,bounds.height,1,screen);
                    var icon = button.Q("icon");
                    Assert.AreEqual(48,icon.worldBound.width,1,screen);
                    Assert.AreEqual(48,icon.worldBound.height,1,screen);
                    Assert.AreEqual(bounds.center.x,icon.worldBound.center.x,1,screen);
                    Assert.AreEqual(bounds.center.y,icon.worldBound.center.y,1,screen);
                    Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.x,screen);
                    Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.y,screen);
                }
                var close = root.Q("outfit-close");
                var heroName = root.Q<Label>("outfit-name");
                if (screen == "Wardrobe")
                {
                    Assert.AreEqual(DisplayStyle.Flex,close.resolvedStyle.display);
                    Assert.AreEqual(DisplayStyle.Flex,heroName.resolvedStyle.display);
                    Assert.Greater(heroName.worldBound.xMin,close.worldBound.xMax);
                    Assert.AreEqual(close.worldBound.center.y,heroName.worldBound.center.y,1);
                    Assert.LessOrEqual(heroName.worldBound.xMax,scroll.xMax);
                    Assert.Less(heroName.worldBound.yMax,scroll.yMin);
                    for (int i=1;i<=OutfitCode.Count;i++)
                    foreach (bool english in new[] {false,true})
                    {
                        string name = OutfitEditor.CharacterName(english,i);
                        var size = heroName.MeasureTextSize(name,0,VisualElement.MeasureMode.Undefined,
                            0,VisualElement.MeasureMode.Undefined);
                        Assert.LessOrEqual(size.x,heroName.contentRect.width,name);
                        Assert.LessOrEqual(size.y,heroName.contentRect.height,name);
                    }
                    Assert.AreEqual(root.worldBound.yMin+28,close.worldBound.yMin,1,screen);
                    Assert.AreEqual(close.worldBound.xMin,first.xMin,1,screen);
                    Assert.AreEqual(close.worldBound.yMax+12,first.yMin,1,screen);
                    Assert.IsNull(root.Q("animations"));
                    continue;
                }
                Assert.AreEqual(DisplayStyle.None,close.resolvedStyle.display);
                Assert.AreEqual(DisplayStyle.None,heroName.resolvedStyle.display);
                Assert.AreEqual(root.worldBound.yMin+28,first.yMin,1,screen);
                var controls = root.Q("animations");
                Assert.AreEqual(24,controls.worldBound.yMin-scroll.yMax,1,screen);
                Assert.AreEqual(first.xMin,controls.worldBound.xMin,1,screen);
                Assert.LessOrEqual(controls.worldBound.yMax,root.worldBound.yMax,screen);
                foreach (string name in new[] {"run","jump","attack","death"})
                {
                    LayoutPreview.AssertCaptionFits(controls.Q(name));
                    var action = controls.Q(name).Q<Button>();
                    Assert.AreEqual(48,action.worldBound.height,1,name);
                    Assert.IsFalse(drag.Overlaps(action.worldBound),name);
                }
                var death = controls.Q("death");
                death.Q<Label>("caption").text = "Повторить";
                yield return preview.Layout();
                LayoutPreview.AssertCaptionFits(death);
            }
        }

        [UnityTest]
        public IEnumerator LongerRosterWrapsAndScrollsWithoutMovingOtherControls()
        {
            foreach (string screen in new[] {"Wardrobe","Galleries/Customization"})
            {
                using var preview = new LayoutPreview(screen,980,720);
                var root = preview.Root;
                var scroll = root.Q<ScrollView>("portrait-scroll");
                var grid = root.Q("characters");
                var fixedControl = root.Q(screen=="Wardrobe" ? "outfit-close" : "animations");
                yield return preview.Layout();
                var anchor = fixedControl.worldBound;
                var cell = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    "Assets/SpellBrawl/UI/Components/SelectionSlot.uxml");
                while (grid.childCount<96)
                {
                    var extra = cell.CloneTree();
                    extra.AddToClassList("portrait");
                    grid.Add(extra);
                }
                yield return preview.Layout();
                yield return preview.Layout();
                var first = grid[0].worldBound;
                int columns = 1;
                while (columns<grid.childCount && grid[columns].worldBound.yMin==first.yMin) columns++;
                Assert.That(columns,Is.InRange(5,grid.childCount-1),screen);
                for (int i=0; i<grid.childCount; i++)
                {
                    var rect = grid[i].worldBound;
                    Assert.AreEqual(first.xMin+i%columns*60,rect.xMin,1,screen);
                    Assert.AreEqual(first.yMin+i/columns*60,rect.yMin,1,screen);
                    Assert.LessOrEqual(rect.xMax,scroll.contentViewport.worldBound.xMax,screen);
                }
                var last = grid[grid.childCount-1];
                Assert.Greater(last.worldBound.yMin,scroll.worldBound.yMax,screen);
                scroll.ScrollTo(last);
                yield return preview.Layout();
                Assert.LessOrEqual(last.worldBound.yMax,scroll.worldBound.yMax+1,screen);
                Assert.GreaterOrEqual(last.worldBound.yMin,scroll.worldBound.yMin-1,screen);
                Assert.AreEqual(anchor,fixedControl.worldBound,screen);
                Assert.IsFalse(scroll.worldBound.Overlaps(anchor),screen);
            }
        }

        [Test]
        public void CharacterNamesAndPortraitsExistForAllPresets()
        {
            (string key,string ru,string en)[] expected = {
                ("Lotti", "Лотти", "Lotti"),
                ("Cannoli", "Шеф Канноли", "Chef Cannoli"),
                ("Grimhay", "Пугало", "Grimhay"),
                ("Pixelia", "Пикселия", "Pixelia"),
                ("Morrow", "Морроу", "Istra Morrow of Cistern"),
                ("Pebble", "Пеббл", "Istra Pebble of Switchyard"),
                ("Otto", "Отто", "Tea-Kettle Otto"),
                ("Pippik", "Пиппик", "Pippik Azoth"),
                ("Vulkrel", "Вулкрел", "Vulkrel Skull-Anvil"),
                ("Kiki", "Кики", "Kiki Taniguchi"),
                ("Crankbox", "Кранкбокс", "Crankbox Junior"),
                ("Cedric", "Седрик", "Cedric Boxwood"),
                ("Nora", "Нора", "Nora Emberhearth"),
                ("Haruto", "Харуто", "Haruto Kawanishi"),
                ("Kheper", "Хепер-Сет", "Kheper-Set Dunewarden"),
                ("Orin", "Орин", "Orin Tschudi"),
                ("Pietro", "Пьетро", "Pietro Salto"),
                ("Grubba", "Грабба", "Grubba Helt"),
                ("Tovan", "Тован", "Tovan Flint of Glasshouse"),
                ("Hamish", "Хэмиш", "Hamish MacAllister"),
                ("Mirell", "Мирелл", "Mirell Durnak"),
                ("Buzzy", "Баззи", "Buzzy Cathode"),
                ("Pippa", "Пиппа", "Pippa Turnstile"),
                ("Gaspard", "Гаспар", "Gaspard Valais"),
                ("Chamomile", "Ромашка", "Chamomile Teaspout"),
                ("Mochi", "Моти", "Mochi Sakurazaka")
            };
            var art = new System.Collections.Generic.HashSet<string>();
            Assert.AreEqual(expected.Length,OutfitEditor.CharacterCount);
            Assert.AreEqual(OutfitCode.Count,OutfitEditor.CharacterCount);
            for (int i = 0; i < expected.Length; i++)
            {
                var (key,ru,en) = expected[i];
                Assert.AreEqual(ru,OutfitEditor.CharacterName(false,i+1));
                Assert.AreEqual(en,OutfitEditor.CharacterName(true,i+1));
                var icon = OutfitEditor.Portrait(i+1);
                Assert.AreEqual(key,icon.ToString());
                var portrait = Icons.Menu(icon);
                Assert.IsNotNull(portrait,key);
                Assert.AreEqual(key,portrait.name);
                Assert.AreEqual(16,portrait.width);
                Assert.AreEqual(16,portrait.height);
                Assert.AreEqual(UnityEngine.FilterMode.Point,portrait.filterMode);
                Assert.IsTrue(art.Add(System.Convert.ToBase64String(portrait.GetRawTextureData())),key);
            }
        }
    }
}
