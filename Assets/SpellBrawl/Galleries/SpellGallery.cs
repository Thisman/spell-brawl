#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class SpellGallery : Gallery
    {
        WorldView world;
        SpellDemo demo;
        MatchState frame;
        bool paused;
        float balance;
        float yaw = -.53f, zoom = 1;
        int tab;
        readonly int[] first = { 0, Cards.UltimateStart, Cards.ItemStart, Cards.All.Length };
        int[] current = { Cards.IndexOf("fireball"), Cards.UltimateStart, Cards.ItemStart };
        protected override void CreateView()
        {
            world = new WorldView(view, Maps.Default);
            Select(current[tab]);
        }
        void Select(int index)
        {
            world.Clear();
            balance = 0;
            paused = false;
            demo = new SpellDemo(index, skin, outfit);
            frame = demo.match.Snapshot();
            current[tab] = index;
        }
        void Next(int n)
        {
            int count = first[tab+1] - first[tab];
            Select(first[tab] + (demo.index - first[tab] + n + count) % count);
        }
        void Update()
        {
            if (Mode != Viewport.Play) return;
            if (MenuActive())return;
            if (GameInput.Down(Key.LeftArrow)) Next(-1);
            if (GameInput.Down(Key.RightArrow)) Next(1);
            if (GameInput.Down(Key.Space)) paused = !paused;
            if (GameInput.Down(Key.R)) Select(demo.index);
            if (GameInput.Holding && GameInput.Position.x > Screen.width * .48f)
                yaw += GameInput.Delta.x * .004f * ui.Settings.Sensitivity;
            zoom = Mathf.Clamp(zoom - GameInput.Wheel*.03f*ui.Settings.ScrollSpeed, .68f, 1.65f);
            float dt = paused ? 0 : Mathf.Min(.12f, Time.deltaTime);
            balance += dt;
            while (balance >= Match.Tick)
            {
                balance -= (float)Match.Tick;
                demo.Step();
            }
            if (demo.Steps >= demo.length * 30) Select(demo.index);
            float pitch = .52f;
            Vector3 eye = new Vector3(0, 1, 0) - Quaternion.Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0) * Vector3.forward * (14 * zoom);
            var projection = Matrix4x4.Perspective(56, view.aspect, .1f, 330);
            projection.m02 = -.43f;
            view.projectionMatrix = projection;
            frame = demo.match.Snapshot();
            world.Render(frame, demo.Steps/30f, dt, "p0", "", eye, yaw, pitch, false, Vector3.zero, false);
        }

        protected override void Draw()
        {
            ui.Panel(Box(0, 0, 400, 648));
            ui.Label(Box(0, 13, 400, 40), T("Испытания магии", "Spell trials"), 25, Gold);
            for (int i = 0; i < 3; i++)
            {
                string text = i == 0 ? T("Заклинания", "Spells") : i == 1 ? T("Ульты", "Ultimates") : T("Предметы", "Items");
                if (ui.Button(Box(19 + i*122, 63, 117, 41), text, 14, i == tab))
                {
                    tab = i;
                    Select(current[tab]);
                }
            }
            for (int i = first[tab]; i < first[tab+1]; i++)
            {
                int j = i - first[tab];
                var rect = Box(20 + j%6 * 61, 119 + j/6 * 59, 55, 53);
                var card = Cards.All[i];
                bool chosen = demo.index == i;
                if (ui.Button(rect, "", 16, chosen, chosen ? Gold : Hex("#463368"))) Select(i);
                ui.Hint(rect,english ? card.nameEn : card.nameRu);
                ui.Art(new Rect(rect.x+6, rect.y+3, 43, 43),card.id);
            }
            var c = Cards.All[demo.index];
            var tint = Hex(c.color);
            if (tab > 0)
            {
                float yArt = tab == 1 ? 277 : 313;
                float size = tab == 1 ? 156 : 129;
                ui.Card(Box((400-size)*.5f, yArt, size, size), c.id);
            }
            ui.Fill(Box(22, 477, 356, 2), tint);
            ui.Label(Box(23, 483, 352, 36), english ? c.nameEn : c.nameRu, 21, Color.white, TextAnchor.MiddleLeft);
            string value = c.cd.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var cd = c.cd > 0 ? "   /   " + (english ? value : value.Replace('.', ',')) + T(" с", " s") : "";
            ui.Label(Box(23, 520, 353, 25), (english ? c.typeEn : c.typeRu) + cd, 16, tint, TextAnchor.MiddleLeft);
            ui.Label(Box(23, 553, 353, 83), english ? c.descEn : c.descRu, 15, Pale, TextAnchor.UpperLeft);
            float center = ui.Width * .72f, y = ui.Height - 92;
            if (ui.Button(new Rect(center-208, y, 52, 48), "<", 23)) Next(-1);
            if (ui.Button(new Rect(center-149, y, 145, 48), paused ? T("Продолжить","Resume") : T("Пауза","Pause"), 16)) paused = !paused;
            if (ui.Button(new Rect(center+3, y, 145, 48), T("Повторить","Replay"), 16, true)) Select(demo.index);
            if (ui.Button(new Rect(center+156, y, 52, 48), ">", 23)) Next(1);
            ui.Fill(new Rect(center-205, y-15, 410, 5), Ink);
            ui.Fill(new Rect(center-205, y-15, 410 * (float)(demo.Steps / (demo.length * 30)), 5), tint);
            foreach (var p in frame.players)
            {
                if (!p.alive) continue;
                var screen = view.WorldToScreenPoint(WorldView.LabelPosition(p));
                if (screen.z <= 0) continue;
                float px = screen.x / ui.Scale - 31, py = ui.Height - screen.y / ui.Scale - 5;
                if (px < left + 408 || py < 132 || py > y - 25) continue;
                bool showHealth = tab == 2 && p.team == 1;
                ui.Fill(new Rect(px,py,62,9), Ink);
                ui.Fill(new Rect(px+2,py+2,58 * (float)(p.hp / p.maxHp),5), p.team == 1 ? Gold : Hex("#ff6683"));
                if (showHealth)
                {
                    ui.Fill(new Rect(px-10,py-22,82,22), Ink);
                    ui.Label(new Rect(px-10,py-22,82,22), Mathf.CeilToInt((float)p.hp) + "/" + p.maxHp, 14, Gold);
                }
            }
        }
        protected override void ReleaseView() => world?.Dispose();
    }
}
#endif
