using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // Server snapshots and SoloSession drive the same draft, camera, HUD and results.
    public sealed partial class LocalGame : MonoBehaviour
    {
        readonly Key[] spells = { Key.Q, Key.E, Key.F, Key.R };
        readonly string[] bots = { "Buckwheat", "Grandpa Hex", "Master Mash", "Donut", "Dumpling",
            "Nibbles", "Trickster", "Grill", "Splat" };
        const string Pref = "spellbrawl.";
        static double Now => Time.realtimeSinceStartupAsDouble;
        readonly MatchInput input = new MatchInput();
        Camera view;
        LocalUi ui;
        LocalAudio audioFx;
        Texture2D title;
        DressingRoom display;
        WorldView world;
        SoloSession session;
        MatchState frame;
        PlayerState[] scores;
        PlayerState Me => frame.players[0];
        PlayerState Actor => frame.players[watch];
        int skin, outfit, watch, serial, count;
        string playerName;
        bool english, overlay, look, locked, defaultName, preferencesDirty;
        float yaw, pitch, zoom, turn, shake, clock;
        Vector3 aim;
        readonly List<(Point subject, Vector3 from, Vector3 to)> tweens = new List<(Point, Vector3, Vector3)>();
        readonly List<(BattleEvent hit, float start)> numbers = new List<(BattleEvent, float)>();
        readonly List<(BattleEvent death, float start)> feed = new List<(BattleEvent, float)>();
        float sampleTime, sampleLength;
        float deathStart, deathDuration;
        bool Dying => deathDuration > 0;
        float DeathProgress => Dying ? (Time.unscaledTime-deathStart)/deathDuration : -1;

        string T(string ru, string en) => english ? en : ru;
        string PlayerName(PlayerState p)
        {
            if (p == null) return T("Лава", "Lava");
            int i = english && p.bot ? Array.IndexOf(Cards.BotNames, p.name) : -1;
            return i < 0 ? p.name : bots[i];
        }

        int menuVersion;

        void OnEnable()
        {
            if (ui!=null) return;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseResources;
            GameInput.Enable();
#endif
            Application.runInBackground = true;
            view = GetComponent<Camera>();
            ui = new LocalUi(gameObject);
            audioFx = ui.Audio;
            title = DressingRoom.LoadImage("Title");
            skin = Clamp(PlayerPrefs.GetInt(Pref+"skin"), 0, 5);
            outfit = Clamp(PlayerPrefs.GetInt(Pref+"outfit"), 0, 63);
            english = PlayerPrefs.GetString(Pref+"language") == "en";
            playerName = PlayerPrefs.GetString(Pref+"name");
            defaultName = string.IsNullOrWhiteSpace(playerName);
            if (defaultName) playerName = T("Магистр Бум", "Master Boom");
            Home();
#if UNITY_WEBGL && !UNITY_EDITOR
            metrica = RelayPlay.Enabled && SpellBrawl_StartMetrica(Application.version)!=0;
#endif
            if (GameEntry.Testing) Debug.Log("SB_TEST ready");
            invitation = RoomClient.InviteCode(Application.absoluteURL);
            if (RoomClient.CanResume)
            {
                if (invitation.Length == 0 || invitation == RoomClient.ResumeCode) Connect("resume");
                return;
            }
            int version = menuVersion;
            BrowserSession.LoadSeat((code,key) =>
            {
                // A slow response must never interrupt a new game or dialogue.
                if (!this || version != menuVersion || Room != null || popup != Popup.None) return;
                if (invitation.Length != 0 && code != invitation) return;
                if (RoomClient.RestoreSeat(code,key)) Connect("resume");
            });
        }

        void Store()
        {
            // Only explicit menu edits write preferences. Opening a scene,
            // starting a test round or displaying a default name must not.
            if (!preferencesDirty) return;
            PlayerPrefs.Save();
            preferencesDirty = false;
        }

        OutfitEditor customization;
        int previewOutfit;

        void OpenCustomization()
        {
            Store();
            ++menuVersion;
            ui.Focus(null);
            editingName = false;
            previewOutfit = outfit;
            customization = new OutfitEditor(ui);
        }

        void CloseCustomization()
        {
            customization?.Dispose();
            customization = null;
        }

        void Home()
        {
            ui.CloseSettings();
            CloseCustomization();
            ++menuVersion;
            if (Room != null) ReportExit();
            if (Room != null && Room.phase != "connecting") invitation = "";
            nextPick = 0;
            online?.Dispose();
            online = null;
            session = null;
            leaving = false;
            lastPhase = null;
            previousPlayers = 0;
            popup = Popup.None;
            notice = null;
            ResetView();
        }

        void ResetView()
        {
            frame = null;
            scores = null;
            deathDuration = 0;
            overlay = look = false;
            ClearControls();
            MouseMode();
            world?.Dispose();
            world = null;
            display ??= new DressingRoom(view);
            turn = .65f;
            yaw = -.28f;
            numbers.Clear();
            feed.Clear();
            tweens.Clear();
        }

        void StartRound()
        {
            if (string.IsNullOrWhiteSpace(playerName))
            {
                Report(T("Введите имя мага", "Enter your mage’s name"));
                return;
            }
            Home();
            Store();
            session = new SoloSession(playerName.Trim(), skin, outfit, "ffa");
            audioFx.Play("join");
            session.RoomChanged += ReportRoom;
            session.Frame += Receive;
            session.Start(Now);
        }

        void MouseMode(bool request = false)
        {
            bool capture = request && look && !overlay && scores == null && !leaving && !ShowTouchHud && !GameInput.Touching;
            if (!capture) hadLock = false;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        void ToggleMenu()
        {
            overlay = !overlay;
            audioFx.Play(overlay ? "click" : "back");
            if (overlay && frame!=null && scores==null) { ClearControls(); Submit(new MatchInput()); }
            MouseMode();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && frame != null && !overlay && scores == null) ToggleMenu();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) OnApplicationFocus(false);
        }

        // Convert the clear area between controls to top-left viewport coordinates.
        Rect MobilePreview()
        {
            if (!ShowTouchHud || W<=0 || H<=0) return default;
            Rect box = customization != null
                ? new TouchOutfitLayout(W,H,ui.TouchSize).Preview
                : new MainMenuLayout(W,H,true,false,ui.TouchSize).Preview;
            Rect safe = LocalUi.ScreenArea;
            float scale=LocalUi.DisplayScale(safe.width,safe.height);
            return new Rect((safe.x + box.x*scale)/Screen.width,
                (Screen.height-safe.yMax + box.y*scale)/Screen.height,
                box.width*scale/Screen.width,box.height*scale/Screen.height);
        }

        void UpdateMenuModel(float t, float dt)
        {
            turn *= Exp(-dt*9);
            display.Tick(t, dt, skin, outfit, yaw + Sin(t*.86f)*.067f + turn,preview:MobilePreview());
        }

        void Update()
        {
            float dt = Min(.12f, Time.unscaledDeltaTime), t = Time.unscaledTime;
            UpdateInputMode();
            online?.Update(Now);
            display?.SetVisible(Room == null || Room.phase == "connecting");
            ReportSample();
            CheckConnection();
            if (LocalUi.Mode != LocalUi.Viewport.Play)
            {
                if (!blocked && frame != null)
                {
                    ClearControls();
                    MouseMode();
                    Submit(new MatchInput());
                }
                customization?.StopDragging();
                blocked = true;
                session?.Update(Now);
                return;
            }
            blocked = false;
            if (!leaving && GameInput.Down(Key.Escape) &&
                (ui.SettingsVisible || popup!=Popup.None || customization!=null || Room!=null))
            {
                if (ui.SettingsVisible) { ui.CloseSettings(); audioFx.Play("back"); }
                else if (popup != Popup.None) { popup = Popup.None; ui.Focus(null); audioFx.Play("back"); }
                else if (customization != null)
                {
                    CloseCustomization();
                    UpdateMenuModel(t,dt);
                    audioFx.Play("back");
                }
                else ToggleMenu();
                return;
            }
            if (customization != null)
            {
                if (ui.SettingsVisible) { customization.StopDragging(); return; }
                float angle = customization.Update(ref previewOutfit,dt);
                display.Tick(t,dt,skin,previewOutfit,angle + Sin(t*.86f)*.067f,preview:MobilePreview());
                return;
            }
            if (Room == null || Room.phase == "connecting" || Room.phase == "lobby")
            {
                if (Room == null && !overlay && !ui.SettingsVisible && popup == Popup.None && !editingName)
                {
                    int offset = (GameInput.Down(Key.RightArrow) ? 1 : 0) - (GameInput.Down(Key.LeftArrow) ? 1 : 0);
                    if (offset != 0) { ChangeSkin(skin+offset); audioFx.Play("click"); }
                }
                if (Room == null && !overlay && !ui.SettingsVisible && popup == Popup.None && GameInput.Holding && GameInput.Position.x > Screen.width * .5f)
                    yaw += GameInput.Delta.x*.012f*ui.Settings.Sensitivity;
                UpdateMenuModel(t,dt);
                return;
            }
            if (!ui.SettingsVisible && GameInput.Down(Key.M)) audioFx.Toggle();
            if (Room.phase == "draft")
            {
                display.Tick(t, dt, skin, outfit, yaw);
                if (!overlay && !ui.SettingsVisible && popup == Popup.None)
                    for (int i = 0; i < 3; ++i)
                        if (GameInput.Down(Key.Digit1 + i)) { UiPick(i); break; }
            }
            session?.Update(Now);
            if (frame == null) return;
            int next = Room.phase == "countdown" ? CeilToInt((float)Remaining) : 0;
            if (next != count)
            {
                count = next;
                audioFx.Play(count > 0 ? "count" : "start");
            }
            clock += dt;
            Blend(Clamp01((t-sampleTime)/sampleLength));
            UpdateOutcome();
            if (CanControl) CameraControl(dt);
            DrawWorld(dt);
        }

        double nextPick;
        void UiPick(int index)
        {
            if (Now < nextPick) return;
            nextPick = Now + .165;
            Pick(index);
        }

        void Pick(int index)
        {
            if (Room.step >= 7 || Room.choices == null || index >= Room.choices.Length ||
                online?.Busy == true || leaving) return;
            audioFx.Play("pick");
            if (online != null) online.Pick(Room.step, Room.choices[index], Now);
            else session.Pick(Room.step, Room.choices[index], Now);
        }

        // Snapshots arrive at 20 Hz. Interpolate positions between frames,
        // except for teleports. Never move or lerp the simulation's players.
        void Receive(MatchState state)
        {
            if (scores != null) return;
            if (online == null) ReportFrame(state);
            if (frame == null)
            {
                display.Dispose();
                display = null;
                world = new WorldView(view, state.map);
                pitch = .37f;
                zoom = 1;
                look = true;
                popup = Popup.None;
                yaw = Atan2((float)-state.players[0].x, (float)state.players[0].z);
                clock = (float)state.time;
                shake = watch = serial = count = 0;
                MouseMode();
            }
            Blend(1);
            tweens.Clear();
            void Track(Point from, Point to)
            {
                if (online?.Predicting == true) return;
                if (from != null && Maps.Hypot(from.x-to.x, from.z-to.z) <= 3)
                    tweens.Add((to, WorldView.Position(from), WorldView.Position(to)));
            }
            sampleTime = Time.unscaledTime;
            sampleLength = Max(.028f, (float)(state.time - (frame?.time ?? 0)));
            if (frame != null && online?.Predicting != true)
            {
                for (int i = 0; i < state.players.Length; ++i)
                {
                    var p = state.players[i];
                    var previous = i < frame.players.Length && frame.players[i].id == p.id ?
                        frame.players[i] : Array.Find(frame.players,q=>q.id == p.id);
                    if (p.alive) Track(previous,p);
                }
                int iShot = 0;
                foreach (var shot in state.shots)
                {
                    while (iShot < frame.shots.Length && frame.shots[iShot].id < shot.id) ++iShot;
                    if (iShot < frame.shots.Length && frame.shots[iShot].id == shot.id)
                        Track(frame.shots[iShot], shot);
                }
            }
            if (frame != null && frame.time < 90 && state.time >= 90) audioFx.Play("zone");
            // Both clients put the local player first. A reconnect can start
            // with an already dead player and must not replay the elimination.
            if (frame != null && Me.alive && !state.players[0].alive)
            {
                ClearControls();
                deathStart = sampleTime;
                deathDuration = world.MageAnimation.DeathDuration;
            }
            frame = state;
            if (watch >= frame.players.Length) watch = 0;
            if (Array.Exists(state.events,e=>e.seen)) state.events = Array.FindAll(state.events,e=>!e.seen);
            foreach (var e in state.events)
            {
                bool own = e.owner == Me.id;
                if (e.kind == "death" && (own || e.target == Me.id)) audioFx.Play("death");
                if (e.kind == "hit" && e.target == Me.id)
                {
                    hurtAt = sampleTime;
                    audioFx.Play("hurt");
                    shake = Min(.115f, (float)e.damage*.005f);
                }
                if (own && e.kind == "hit") { hitAt = sampleTime; contact = AimCursor; }
                if (own && (e.kind == "jump" || e.kind == "hit" || e.kind == "shoot")) audioFx.Play(e.kind);
                if (own && e.kind == "cast") audioFx.Play(e.spell == Me.picks[3] ? "ult" : e.spell switch
                {
                    "fireball" or "geyser" or "trail" or "bomb" => "fire",
                    "ice" or "frost" => "ice",
                    "blink" or "swap" or "portal" or "rewind" => "warp",
                    "chain" or "ray" => "shock",
                    _ => "cast"
                });
                if ((e.kind == "hit" || e.kind == "heal") && e.owner == Me.id) numbers.Add((e, sampleTime));
                if (e.kind == "death") feed.Add((e, sampleTime));
            }
        }

        // A final snapshot may be the last one received. Advance the camera
        // and results on the local clock even if no more snapshots arrive.
        void UpdateOutcome()
        {
            if (scores != null) return;
            if (Dying && DeathProgress < 1) return;
            deathDuration = 0;
            if (!Actor.alive)
            {
                int next = Array.FindIndex(frame.players, p=>p.alive && p.team == Me.team);
                if (next < 0) next = Array.FindIndex(frame.players, p=>p.alive);
                if (next >= 0) watch = next;
            }
            if (frame.winner == null) return;
            popup = Popup.None;
            audioFx.Play(frame.winner.id == Me.id || (Me.team != 0 && frame.winner.team == Me.team) ? "win" : "lose");
            scores = (PlayerState[])frame.players.Clone();
            Array.Sort(scores, (a,b)=>a.alive != b.alive ? b.alive.CompareTo(a.alive) :
                a.kills != b.kills ? b.kills.CompareTo(a.kills) : b.hp.CompareTo(a.hp));
            overlay = false;
            MouseMode();
        }

        void Blend(float alpha)
        {
            if (online?.Predicting == true) return;
            foreach (var (subject, from, to) in tweens)
            {
                Vector3 p = Vector3.Lerp(from, to, alpha);
                subject.x = p.x;
                subject.y = p.y;
                subject.z = -p.z;
            }
        }

        static int AxisKey(Key key) => GameInput.Held(key) ? 1 : 0;

        void DrawWorld(float dt)
        {
            float death = DeathProgress;
            float close = SmoothStep(0,1,death/.4f);
            float angle = Lerp(pitch,.37f,close);
            float dist = Lerp(11.17f*zoom,5.25f,close), arm = dist*Cos(angle+.145f);
            var position = WorldView.Position(Actor);
            // Follow the falling hat with the camera while the pose stays put.
            if (death>=0) position.y *= 1-Pow(MageModel.HatFall(death),2);
            Vector3 eye = new Vector3(position.x-arm*Sin(yaw), position.y*.57f+dist*Sin(angle+.145f)+.26f,
                position.z-arm*Cos(yaw));
            eye.x += shake * (UnityEngine.Random.value-.5f);
            eye.y += shake * (UnityEngine.Random.value-.5f);
            shake *= Exp(-dt*12);
            bool playing = Room.phase == "play" && CanControl;
            if (Me.alive)
            {
                view.transform.SetPositionAndRotation(eye, Quaternion.Euler(angle*Rad2Deg, yaw*Rad2Deg, 0));
                aim = Aim(view,frame,Actor,AimCursor,input,out locked);
                if (playing) ReadInput();
            }
            world.Render(frame, clock, dt, Actor.id, Me.id, eye, yaw, angle, Me.alive, aim, locked, playing, death);
            // Events are consumed once per network snapshot, never per repaint.
            frame.events = Array.Empty<BattleEvent>();
            numbers.RemoveAll(x=>Time.unscaledTime-x.start > .82f);
            feed.RemoveAll(x=>Time.unscaledTime-x.start > 4);
        }

        internal static Vector3 Aim(Camera view, MatchState frame, PlayerState actor, Vector3 mouse,
                                    MatchInput input, out bool locked)
        {
            Vector3 eye = view.transform.position;
            Vector3 position = WorldView.Position(actor);
            Vector3 direction = view.ScreenPointToRay(mouse).direction;
            Vector3 offset = eye + direction * (eye.y / Max(.001f, -direction.y)) - position;
            float best = float.MaxValue;
            locked = false;
            foreach (var q in frame.players)
            {
                // A lock also sets the detonation distance for aimed projectiles.
                // An intangible body cannot intercept the cursor or shorten a shot.
                if (!q.alive || q.veil || q.id == actor.id || (q.team != 0 && q.team == actor.team)) continue;
                var point = WorldView.Position(q);
                Vector3 head = view.WorldToScreenPoint(point + Vector3.up*1.86f);
                Vector3 feet = view.WorldToScreenPoint(point);
                float diff = new Vector2(head.x-mouse.x, Clamp(mouse.y, feet.y, head.y)-mouse.y).magnitude;
                if (head.z <= 0 || diff >= Max(11,(head.y-feet.y)*.46f) || diff >= best) continue;
                if (frame.map == "ruins")
                {
                    double x = q.x-actor.x, z = q.z-actor.z, d = Maps.Hypot(x,z);
                    if (d>0 && Maps.WallRange(actor,x/d,z/d,d)<d) continue;
                }
                best = diff;
                offset = point-position;
                locked = true;
            }
            offset.y = 0;
            input.d = Clamp(offset.magnitude, 1, 36);
            offset.Normalize();
            input.ax = offset.x;
            input.az = -offset.z;
            var pointOnGround = position + offset * (float)input.d;
            pointOnGround.y = 0;
            return pointOnGround;
        }

        void Send(int cast)
        {
            input.cast = cast;
            input.seq = ++serial;
            Submit(input);
            input.jump = false;
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseResources;
#endif
            if (Room != null) ReportExit();
            ReleaseResources();
        }

        void ReleaseResources()
        {
            if (ui==null) return;
            Store();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CloseCustomization();
            world?.Dispose();
            display?.Dispose();
            online?.Dispose();
            check?.Dispose();
            ui.Dispose();
            ui = null;
            if (stickTrack) Destroy(stickTrack);
            Destroy(title);
        }
    }
}
