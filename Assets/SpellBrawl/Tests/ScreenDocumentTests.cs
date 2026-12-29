using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class ScreenDocumentTests
    {
        const string Base = "Assets/SpellBrawl/";

        [TestCase("Main")]
        [TestCase("Wardrobe")]
        [TestCase("Lobby")]
        [TestCase("Preparation")]
        [TestCase("Settings")]
        [TestCase("Battle")]
        public void ScreensAvoidLegacyBackgroundImages(string scene)
        {
            var assets = AssetDatabase.GetDependencies(Base+"Scenes/Game/"+scene+".unity");
            foreach (var art in new[] {"Dusk","Market","Elements","Resources/Title"})
                CollectionAssert.DoesNotContain(assets,Base+"Art/UI/"+art+".png",scene);
        }

        static void AssertBounds(Rect expected,VisualElement element)
        {
            var actual = element.worldBound;
            Assert.AreEqual(expected.xMin,actual.xMin,1,element.name);
            Assert.AreEqual(expected.yMin,actual.yMin,1,element.name);
            Assert.AreEqual(expected.xMax,actual.xMax,1,element.name);
            Assert.AreEqual(expected.yMax,actual.yMax,1,element.name);
        }

        [UnityTest]
        public IEnumerator PagesFillTheViewportAtEveryAspectRatio()
        {
            foreach (var name in new[] {"Main","Wardrobe","Lobby","Preparation","Settings","Battle"})
            {
                using var preview = new LayoutPreview(name,980,720);
                var tree = preview.Root;
                var content = tree.Q(className:"game");
                var fill = tree.Q("page-fill");
                yield return preview.Layout();
                if (name is "Main" or "Wardrobe")
                    Assert.IsNull(fill,"Do not obscure the 3D model");
                else
                {
                    Assert.AreSame(tree[0],fill,name);
                    Assert.AreEqual(PickingMode.Ignore,fill.pickingMode);
                    Assert.AreEqual(name=="Battle" ? DisplayStyle.None : DisplayStyle.Flex,fill.resolvedStyle.display,name);
                }

                // The third case has a notch and unequal top and bottom insets.
                foreach (var (w,h,area) in new[] {
                    (768,600,new Rect(0,0,768,600)),
                    (1280,720,new Rect(0,0,1280,720)),
                    (2340,1080,new Rect(84,27,2214,1041)) })
                {
                    float scale = LocalUi.DisplayScale(area.width,area.height);
                    tree.style.width = w/scale;
                    tree.style.height = h/scale;
                    DocumentView.ApplySafeArea(content,area,w,h,scale);
                    DocumentView.ShowLayer(content,fill,true,name!="Battle");
                    yield return preview.Layout();
                    var safe = new Rect(tree.worldBound.x+area.x/scale,tree.worldBound.y+(h-area.yMax)/scale,
                        area.width/scale,area.height/scale);
                    AssertBounds(safe,content);
                    AssertBounds(safe,content[0]);
                    if (fill==null) continue;
                    if (name=="Battle")
                    {
                        Assert.AreEqual(DisplayStyle.None,fill.resolvedStyle.display,"HUD must reveal the arena");
                        content.Q("hud").style.display = DisplayStyle.None;
                        content.Q("results").style.display = DisplayStyle.Flex;
                        DocumentView.ShowLayer(content,fill,true,true);
                        yield return preview.Layout();
                        AssertBounds(safe,content.Q("results"));
                        content.Q("results").style.display = DisplayStyle.None;
                        content.Q("hud").style.display = DisplayStyle.Flex;
                    }
                    Assert.AreEqual(DisplayStyle.Flex,fill.resolvedStyle.display,name);
                    Assert.AreEqual(new Color32(10,22,29,163),(Color32)fill.resolvedStyle.backgroundColor,name);
                    AssertBounds(tree.worldBound,fill);
                }
                DocumentView.ShowLayer(content,fill,false,true);
                yield return preview.Layout();
                Assert.AreEqual(DisplayStyle.None,content.resolvedStyle.display,name);
                if (fill!=null) Assert.AreEqual(DisplayStyle.None,fill.resolvedStyle.display,name);
            }
        }

        static Rect InsideColumn(VisualElement element,Rect column)
        {
            var box = element.worldBound;
            Assert.Greater(box.width,0,element.name);
            Assert.Greater(box.height,0,element.name);
            Assert.GreaterOrEqual(box.xMin,column.xMin,element.name);
            Assert.GreaterOrEqual(box.yMin,column.yMin,element.name);
            Assert.LessOrEqual(box.xMax,column.xMax,element.name);
            Assert.LessOrEqual(box.yMax,column.yMax,element.name);
            return box;
        }

        static void AssertTrialColumns(VisualElement root)
        {
            var view = root.worldBound;
            var trials = root.Q("trials");
            var stage = root.Q("stage");
            Assert.IsNull(root.Q(className:"panel-frame"));
            AssertBounds(new Rect(view.xMin,view.yMin,view.width*.45f,view.height),trials);
            AssertBounds(new Rect(view.xMin+view.width*.45f,view.yMin,view.width*.55f,view.height),stage);
            Assert.AreEqual(view.width*.45f,trials.worldBound.width,.01f);
            Assert.AreEqual(trials.worldBound.xMax,stage.worldBound.xMin,.01f);
            var tabs = InsideColumn(trials.Q("tabs"),trials.worldBound);
            Assert.LessOrEqual(InsideColumn(trials.Q("title"),trials.worldBound).yMax,tabs.yMin);
            float left = tabs.xMin;
            foreach (var tab in trials.Q("tabs").Children())
            {
                var button = InsideColumn(tab,tabs);
                Assert.GreaterOrEqual(button.xMin,left,tab.name);
                LayoutPreview.AssertCaptionFits(tab);
                left = button.xMax;
            }
            InsideColumn(root.Q("playback"),stage.worldBound);
        }

        [UnityTest]
        public IEnumerator SpellGalleryKeepsTheGridAndDetailsInTheLeftColumn()
        {
            using var preview = new LayoutPreview("Galleries/Spells",980,720);
            var panel = preview.Root.Q("trials");
            var scroll = panel.Q<ScrollView>("catalog-scroll");
            var tiles = panel.Q("tiles");
            var art = panel.Q("preview");
            var first = new[] {0,Cards.UltimateStart,Cards.ItemStart,Cards.All.Length};
            foreach (int width in new[] {980,1280,1680})
            for (int tab=0;tab<3;tab++)
            {
                preview.Root.style.width = width;
                int count = first[tab+1]-first[tab];
                Assert.GreaterOrEqual(tiles.childCount,count);
                for (int i=0;i<tiles.childCount;i++)
                    tiles[i].style.display = i<count ? DisplayStyle.Flex : DisplayStyle.None;
                art.style.display = tab==0 ? DisplayStyle.None : DisplayStyle.Flex;
                yield return preview.Layout();
                AssertTrialColumns(preview.Root);
                if (width==980 && tab==0)
                {
                    var tabs = panel.Q("tabs");
                    string[] english = {"Spells","Ultimates","Items"};
                    for (int i=0;i<tabs.childCount;i++) tabs[i].Q<Label>("caption").text = english[i];
                    yield return preview.Layout();
                    AssertTrialColumns(preview.Root);
                }
                float top = panel.Q("tabs").worldBound.yMax;
                float bottom = panel.Q("divider").worldBound.yMin;
                if (tab>0)
                {
                    var picture = InsideColumn(art,panel.worldBound);
                    Assert.LessOrEqual(picture.yMax,bottom);
                    bottom = picture.yMin;
                }
                var area = InsideColumn(scroll,panel.worldBound);
                Assert.GreaterOrEqual(area.yMin,top);
                Assert.LessOrEqual(area.yMax,bottom);
                for (int i=0;i<count;i++)
                {
                    var slot = InsideColumn(tiles[i],scroll.contentViewport.worldBound);
                    Assert.AreEqual(48,slot.height,1,tiles[i].name);
                    Assert.GreaterOrEqual(slot.yMin,top,tiles[i].name);
                    Assert.LessOrEqual(slot.yMax,bottom,tiles[i].name);
                    if (i%6!=0)
                    {
                        Assert.AreEqual(tiles[i-1].worldBound.yMin,slot.yMin,1,tiles[i].name);
                        Assert.LessOrEqual(tiles[i-1].worldBound.xMax,slot.xMin,tiles[i].name);
                    }
                    if (i>=6) Assert.LessOrEqual(tiles[i-6].worldBound.yMax,slot.yMin,tiles[i].name);
                }
                foreach (string field in new[] {"divider","card-name","cooldown","description"})
                {
                    var line = InsideColumn(panel.Q(field),panel.worldBound);
                    Assert.GreaterOrEqual(line.yMin,top,field);
                    top = line.yMax;
                }
            }
        }

        [UnityTest]
        public IEnumerator LongerSpellTabsScrollWithoutMovingTheDetails()
        {
            var cell = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Components/SelectionSlot.uxml");
            foreach (int count in new[] {Cards.UltimateStart,Cards.ItemStart-Cards.UltimateStart,Cards.All.Length-Cards.ItemStart})
            {
                using var preview = new LayoutPreview("Galleries/Spells",980,720);
                var panel = preview.Root.Q("trials");
                var tiles = panel.Q("tiles");
                var scroll = panel.Q<ScrollView>("catalog-scroll");
                var art = panel.Q("preview");
                bool picture = count != Cards.UltimateStart;
                art.style.display = picture ? DisplayStyle.Flex : DisplayStyle.None;
                for (int i=count; i<tiles.childCount; ++i) tiles[i].style.display = DisplayStyle.None;
                yield return preview.Layout();
                var tabs = panel.Q("tabs").worldBound;
                var details = panel.Q("details").worldBound;
                var image = art.worldBound;
                var controls = preview.Root.Q("playback").worldBound;
                for (int i=0; i<48; ++i)
                {
                    var extra = cell.CloneTree();
                    extra.AddToClassList("spell-tile");
                    tiles.Add(extra);
                }
                yield return preview.Layout();
                yield return preview.Layout();
                var viewport = scroll.contentViewport.worldBound;
                var last = tiles[tiles.childCount-1];
                Assert.Greater(last.worldBound.yMin,viewport.yMax);
                Assert.GreaterOrEqual(viewport.yMin,tabs.yMax);
                Assert.LessOrEqual(viewport.yMax,picture ? image.yMin : details.yMin);
                Assert.AreEqual(tiles[0].worldBound.yMin,tiles[5].worldBound.yMin,1);
                Assert.Greater(tiles[6].worldBound.yMin,tiles[5].worldBound.yMin);
                scroll.ScrollTo(last);
                yield return preview.Layout();
                Assert.Less(tiles[0].worldBound.yMax,viewport.yMin);
                Assert.LessOrEqual(last.worldBound.yMax,viewport.yMax+1);
                Assert.GreaterOrEqual(last.worldBound.yMin,viewport.yMin-1);
                Assert.LessOrEqual(last.worldBound.xMax,viewport.xMax+1);
                AssertBounds(tabs,panel.Q("tabs"));
                AssertBounds(details,panel.Q("details"));
                if (picture) AssertBounds(image,art);
                AssertBounds(controls,preview.Root.Q("playback"));
            }
        }

        [UnityTest]
        public IEnumerator EffectGalleryKeepsAllRowsInTheLeftColumn()
        {
            using var preview = new LayoutPreview("Galleries/Effects",980,720);
            var panel = preview.Root.Q("trials");
            var rows = panel.Q("effects");
            var scroll = panel.Q<ScrollView>("catalog-scroll");
            Assert.AreEqual(14,rows.childCount);
            foreach (int width in new[] {980,1280,1680})
            foreach (bool combined in new[] {false,true})
            {
                preview.Root.style.width = width;
                rows.EnableInClassList("combined",combined);
                yield return preview.Layout();
                scroll.ScrollTo(rows[0]);
                yield return preview.Layout();
                AssertTrialColumns(preview.Root);
                var clear = InsideColumn(panel.Q("clear"),panel.worldBound);
                var tabs = panel.Q("tabs").worldBound;
                var controls = preview.Root.Q("playback").worldBound;
                Assert.LessOrEqual(panel.Q("title").worldBound.xMax,clear.xMin);
                Assert.LessOrEqual(clear.yMax,tabs.yMin);
                var area = InsideColumn(scroll,panel.worldBound);
                var viewport = scroll.contentViewport.worldBound;
                Assert.GreaterOrEqual(area.yMin,tabs.yMax);
                Assert.AreEqual(viewport.yMin,rows[0].worldBound.yMin,1);
                var last = rows[rows.childCount-1];
                Assert.Greater(last.worldBound.yMin,viewport.yMax);
                float top = rows.worldBound.yMin;
                for (int i=0;i<rows.childCount;i++)
                {
                    var row = rows[i];
                    var box = InsideColumn(row,rows.worldBound);
                    Assert.AreEqual(48,box.height,1,row.name);
                    Assert.AreEqual(viewport.xMin,box.xMin,1,row.name);
                    Assert.AreEqual(viewport.xMax,box.xMax,1,row.name);
                    Assert.GreaterOrEqual(box.yMin,top,row.name);
                    InsideColumn(row.Q<Button>(),box);
                    LayoutPreview.AssertCaptionFits(row);
                    if (combined)
                    {
                        var check = InsideColumn(row.Q(className:"effect-box"),box);
                        Assert.LessOrEqual(row.Q("caption").worldBound.xMax,check.xMin,row.name);
                    }
                    top = box.yMax;
                }
                scroll.ScrollTo(last);
                yield return preview.Layout();
                Assert.Less(rows[0].worldBound.yMax,viewport.yMin);
                Assert.LessOrEqual(last.worldBound.yMax,viewport.yMax+1);
                Assert.GreaterOrEqual(last.worldBound.yMin,viewport.yMin-1);
                AssertBounds(tabs,panel.Q("tabs"));
                AssertBounds(clear,panel.Q("clear"));
                AssertBounds(controls,preview.Root.Q("playback"));
            }
        }

        [Test]
        public void PreviewPanelAndInputUseTheSameScale()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Base+"UI/GamePanel.asset");
            Assert.AreEqual(PanelScaleMode.ScaleWithScreenSize,panel.scaleMode);
            Assert.AreEqual(PanelScreenMatchMode.Expand,panel.screenMatchMode);
            Assert.AreEqual(1,panel.scale);
            var size = panel.referenceResolution;
            Assert.AreEqual(1,LocalUi.DisplayScale(size.x,2*size.y));
            Assert.AreEqual(1,LocalUi.DisplayScale(2*size.x,size.y));
        }

        [TestCase("Main","play","Быстрая игра")]
        [TestCase("Preparation","choice0","Огненный шар")]
        [TestCase("Overlay","language","RU")]
        [TestCase("Galleries/Spells","spells","Заклинания")]
        [TestCase("Galleries/Effects","stun","Оглушение")]
        [TestCase("Galleries/Customization","attack","Атака")]
        public void DocumentsShowSampleContentBeforePlay(string path,string control,string caption)
        {
            using var preview = new LayoutPreview(path,980,720);
            var slot = preview.Root.Q(control);
            Assert.AreEqual(caption,slot.Q<Label>(path == "Preparation" ? "title" : "caption").text);
            for (var item = slot; item != null; item = item.parent)
                Assert.AreNotEqual(DisplayStyle.None,item.style.display.value,item.name);
        }

        [TestCase("Main")]
        [TestCase("Lobby")]
        [TestCase("Wardrobe")]
        [TestCase("Preparation")]
        [TestCase("Settings")]
        [TestCase("Battle")]
        [TestCase("Overlay")]
        [TestCase("Galleries/Spells")]
        [TestCase("Galleries/Effects")]
        [TestCase("Galleries/Customization")]
        public void EveryButtonResolvesItsPrefabAndOwnsItsVisualTree(string document)
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/"+document+".uxml");
            var root = template.CloneTree();
            var slots = root.Query<PrefabSlot>().ToList();
            Assert.IsNotEmpty(slots);
            var buttons = new HashSet<Button>();
            foreach (var slot in slots)
            {
                Assert.AreEqual(1,slot.childCount,slot.name);
                var instance = slot[0] as TemplateContainer;
                Assert.IsNotNull(instance,slot.name);
                var button = slot.Q<Button>();
                Assert.IsNotNull(button,slot.name);
                string prefab = button.ClassListContains("spell") ? "SpellButton" :
                    button.ClassListContains("selection-cell") ? "SelectionSlot" :
                    button.ClassListContains("gameplay-slot") ? "GameplaySlot" : "ActionButton";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Base+"Prefabs/UI/"+prefab+".prefab");
                Assert.IsNotNull(instance.templateSource,slot.name);
                Assert.AreSame(asset.GetComponent<UIDocument>().visualTreeAsset,instance.templateSource,slot.name);
                Assert.IsTrue(buttons.Add(button));
            }
            CollectionAssert.AreEquivalent(buttons,root.Query<Button>().ToList());
        }

        [TestCase("Game/Main","Main")]
        [TestCase("Game/Lobby","Lobby")]
        [TestCase("Game/Wardrobe","Wardrobe")]
        [TestCase("Game/Preparation","Preparation")]
        [TestCase("Game/Battle","Battle")]
        [TestCase("Game/Settings","Settings")]
        [TestCase("Debug/SpellGallery","Galleries/Spells")]
        [TestCase("Debug/EffectGallery","Galleries/Effects")]
        [TestCase("Debug/ModelGallery","Galleries/Customization")]
        public void ScreensShareTheSameOverlayPrefabAndPanel(string scene,string screen)
        {
            const string overlay = Base+"Prefabs/UI/Overlay.prefab";
            string[] assets = AssetDatabase.GetDependencies(Base+"Scenes/"+scene+".unity");
            CollectionAssert.Contains(assets,overlay);
            CollectionAssert.Contains(assets,Base+"UI/"+screen+".uxml");
            if (scene.StartsWith("Debug/",System.StringComparison.Ordinal))
                CollectionAssert.Contains(assets,Base+"UI/Settings.uxml");
            var document = AssetDatabase.LoadAssetAtPath<GameObject>(overlay).GetComponent<UIDocument>();
            Assert.AreEqual(Base+"UI/Overlay.uxml",AssetDatabase.GetAssetPath(document.visualTreeAsset));
            Assert.AreEqual(Base+"UI/GamePanel.asset",AssetDatabase.GetAssetPath(document.panelSettings));
        }

        [Test]
        public void WardrobeAndCustomizationShareTheSameOutfitDocument()
        {
            foreach (var path in new[] {"Wardrobe","Galleries/Customization"})
            {
                var files = AssetDatabase.GetDependencies(Base+"UI/"+path+".uxml");
                CollectionAssert.Contains(files,Base+"UI/Frontend/Outfit.uxml");
                CollectionAssert.Contains(files,Base+"UI/Frontend/OutfitRack.uxml");
            }
        }

        [UnityTest]
        public IEnumerator PixelReliefKeepsButtonBoundsAndInput()
        {
            foreach (string screen in new[] {"Main","Wardrobe","Preparation","Battle","Overlay","Settings","Lobby"})
            {
                using var preview = new LayoutPreview(screen,1280,720);
                yield return preview.Layout();
                var root = preview.Root;
                foreach (var button in root.Query<Button>().ToList())
                {
                    bool card = button.ClassListContains("spell");
                    var shadow = button.Q(className:card ? "panel-shadow" : "pixel-shadow");
                    var bevel = button.Q(className:card ? "panel-bevel" : "pixel-bevel");
                    var face = button.Q(className:card ? "spell-face" :
                        button.ClassListContains("selection-cell") ? "cell-frame" : "button-frame");
                    foreach (var detail in new[]{ shadow,bevel,face })
                    {
                        Assert.IsNotNull(detail,screen);
                        Assert.AreEqual(PickingMode.Ignore,detail.pickingMode);
                        Assert.AreEqual(Position.Absolute,detail.resolvedStyle.position);
                    }
                    foreach (var layer in new[]{face,bevel})
                    {
                        var gradient = layer.resolvedStyle.backgroundImage.gradient;
                        Assert.IsFalse(gradient.IsEmpty(),screen);
                        Assert.AreEqual(-1f,Mathf.Cos(gradient.angle),.001f,screen);
                        var stops = gradient.stops;
                        Assert.AreEqual(stops[0].position,stops[1].position,screen + " hard upper step");
                        Assert.AreEqual(stops[2].position,stops[3].position,screen + " hard lower step");
                    }
                }
                if (screen!="Main" && screen!="Wardrobe") continue;
                var target = root.Q(screen=="Main" ? "play" : "character-1").Q<Button>();
                var cast = target.Q(className:"pixel-shadow").worldBound;
                Assert.AreEqual(48,target.worldBound.height,1);
                Assert.AreEqual(3,cast.xMin-target.worldBound.xMin,1);
                Assert.AreEqual(4,cast.yMax-target.worldBound.yMax,1);
                // LayoutPreview has a 1px host. DocumentSceneTests exercises
                // panel picking on the full-size runtime document.
                Assert.AreEqual(PickingMode.Position,target.pickingMode);
                Assert.IsTrue(target.ContainsPoint(target.WorldToLocal(target.worldBound.center)));
                Assert.IsFalse(target.ContainsPoint(target.WorldToLocal(cast.max-Vector2.one)));
            }
        }

        [UnityTest]
        public IEnumerator PressMovesTheFaceWithoutReversingItsLight()
        {
            using var preview = new LayoutPreview("Battle/Hud",1280,720);
            preview.Root.Q("touch-input").style.visibility = Visibility.Visible;
            yield return preview.Layout();
            foreach (string key in new[] {"up","spell-one"})
            {
                var slot = preview.Root.Q(key);
                var button = slot.Q<Button>();
                var face = button.Q(className:"button-frame");
                var bevel = button.Q(className:"pixel-bevel");
                var icon = button.Q("icon");
                var hit = button.worldBound;
                var frame = face.worldBound;
                var glyph = icon.worldBound;
                var light = bevel.resolvedStyle.borderTopColor;
                float depth = bevel.resolvedStyle.borderBottomWidth;

                slot.AddToClassList("engaged");
                yield return preview.Layout();
                Assert.AreEqual(hit,button.worldBound,key);
                Assert.AreEqual(frame.yMin+3,face.worldBound.yMin,.01f,key);
                Assert.AreEqual(frame.yMax,face.worldBound.yMax,.01f,key);
                Assert.AreEqual(glyph.size,icon.worldBound.size,key);
                Assert.AreEqual(glyph.x,icon.worldBound.x,.01f,key);
                Assert.AreEqual(glyph.y+3,icon.worldBound.y,.01f,key);
                Assert.AreEqual(depth-3,bevel.resolvedStyle.borderBottomWidth,key);
                Assert.AreEqual(light,bevel.resolvedStyle.borderTopColor,key);
                Assert.AreEqual(DisplayStyle.Flex,bevel.Q(className:"pixel-glint").resolvedStyle.display,key);

                slot.RemoveFromClassList("engaged");
                yield return preview.Layout();
                Assert.AreEqual(frame,face.worldBound,key);
                Assert.AreEqual(glyph,icon.worldBound,key);
            }
        }

        [Test]
        public void CardButtonHasSeparateArtAndLocalizedFields()
        {
            var draft = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Battle/Draft.uxml").CloneTree();
            foreach (var path in new[] {"Battle/Draft","Galleries/Spells"})
                CollectionAssert.Contains(AssetDatabase.GetDependencies(Base+"UI/"+path+".uxml"),
                    Base+"UI/Components/CardArt.uxml");
            var choices = draft.Query(className:"choice").ToList();
            Assert.AreEqual(3,choices.Count);
            foreach (var slot in choices)
            {
                Assert.IsNotNull(slot.Q("art"));
                foreach (var field in new[] {"type","title","description","cooldown","shortcut"})
                    Assert.IsNotNull(slot.Q<Label>(field),field);
            }
            foreach (var card in Cards.All)
                Assert.AreEqual(Base+"Art/UI/Resources/Icons/Cards/"+card.id+".png",
                    AssetDatabase.GetAssetPath(Icons.Card(card.id)),card.id);
        }

        [Test]
        public void SettingsLiveInTheirOwnDocumentOutsideOfCommonPopups()
        {
            var overlay = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Overlay.uxml").CloneTree();
            Assert.IsNull(overlay.Q("settings"));
            var settings = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Settings.uxml").CloneTree().Q("settings");
            Assert.IsNotNull(settings);
            Assert.AreEqual(2,settings.Q("settings-tabs").childCount);
            Assert.AreEqual(2,settings.Query(className:"settings-list").ToList().Count);
            Assert.AreEqual(5,settings.Query<Slider>().ToList().Count);
            foreach (var field in new[] {"sound","controls","close","done","mute","invert"})
                Assert.IsNotNull(settings.Q(field).Q<Button>(),field);
            Assert.IsNotNull(overlay.Q("dialog").Q<TextField>("input"));
            Assert.IsNotNull(overlay.Q("pause").Q("preferences").Q<Button>());
        }
    }
}
