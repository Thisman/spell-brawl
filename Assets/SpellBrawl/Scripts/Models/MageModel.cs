using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // Match-controlled animation. The caller sets position and facing and
    // calls Tick using the same clock that drives the rest of the scene.
#if UNITY_EDITOR
    [ExecuteAlways]
#endif
    public sealed class MageModel : MonoBehaviour
    {
        [System.Serializable]
        internal sealed class Style
        {
            public Transform hat, suit, cape, scarf, staff, jewel;
        }

        [Header("Rig")]
        [SerializeField] internal bool detail;
        [SerializeField] internal Transform body, face, arm, shadow;
        [SerializeField] internal Transform[] feet = new Transform[2];
        [SerializeField] internal Style[] styles = new Style[4];
        [SerializeField] internal MeshRenderer[] trailRenderers = System.Array.Empty<MeshRenderer>();

        public int Skin { get; private set; }
        public int Outfit { get; private set; } = -1; // An untouched scene slot has no runtime equipment yet.
        public bool Detail => detail;
        public float IdlePhase { get; private set; }

        readonly Transform[] cloth = new Transform[2];
        Transform hat, staff, jewel;
        Vector3 normalScale, restBody, restFaceScale;
        float[] restJewels;
        float leftFoot, rightFoot;
        MeshRenderer[] rigParts;
        Material[][] originalMaterials;
        internal const int NoCloak = 2; // Keep the existing outfit codes and save format.
        int cloak;
        float stride, attack;
        bool dying;
        Vector3 hatSocket, dropStart;
        Quaternion dropRotation;
        float hatFloor;
        int hatIndex;
        FadingPart[] fadingParts;
        MageAfterimages afterimages;
        internal static float VisualScale(bool rage) => rage ? 2f : 1f;
        const float VeilBrightness = .46f;
        bool dimmed, enlarged;
        MeshRenderer[] surfaces;
        MaterialPropertyBlock appearance;

#if UNITY_EDITOR
        [Header("Scene preview")]
        [Range(0,5)] public int previewSkin;
        public bool previewDaylight;

        void OnEnable() => RefreshPreview();

        void OnValidate()
        {
            // Validation can happen on a loading thread. Touch renderers only
            // after the serialized references are available on the editor thread.
            UnityEditor.EditorApplication.delayCall -= RefreshPreview;
            UnityEditor.EditorApplication.delayCall += RefreshPreview;
        }

        public void RefreshPreview()
        {
            if (!this || Application.isPlaying || !gameObject.scene.IsValid() || !body || rigParts != null) return;
            var library = MageParts.Shared;
            if (library) library.Preview(RigRenderers(),styles,
                Clamp(previewSkin,0,5),!detail && previewDaylight);
        }
#endif

        MeshRenderer[] RigRenderers() => System.Array.FindAll(GetComponentsInChildren<MeshRenderer>(true),
            part => System.Array.IndexOf(trailRenderers,part) < 0);

        internal void Configure(int skin, int outfit, bool daylight)
        {
            if (rigParts == null)
            {
                // Capture the authored rig once, before the first idle pose.
                // Include unselected equipment for future outfit changes.
                normalScale = transform.localScale;
                restBody = body.localPosition;
                restFaceScale = face.localScale;
                leftFoot = feet[0].localPosition.y;
                rightFoot = feet[1].localPosition.y;
                restJewels = System.Array.ConvertAll(styles,style => style.jewel.localPosition.y);
                rigParts = RigRenderers();
                originalMaterials = System.Array.ConvertAll(rigParts,part => part.sharedMaterials);
            }
            else
            {
                ClearEffects();
                afterimages?.Dispose();
                afterimages = null;
                for (int i = 0; i < rigParts.Length; ++i)
                    rigParts[i].sharedMaterials = originalMaterials[i];
            }

            // Remove transient glow, fading and edit-mode preview overrides.
            foreach (var part in rigParts) part.SetPropertyBlock(null);
            stride = attack = 0;
            Skin = skin >= 0 && skin < 6 ? skin : 0;
            Outfit = outfit >= 0 && outfit < 64 ? outfit : 0;
            var library = MageParts.Shared;
            IdlePhase = library.NextIdlePhase();
            Equip(Outfit);
            surfaces = System.Array.FindAll(rigParts,IsEquipped);
            library.Dress(surfaces,jewel,Skin,!detail && daylight);
            if (shadow) surfaces = System.Array.FindAll(surfaces, part => part.transform != shadow);
            Tick(0,0);
        }

        // A scene slot may be prepared before its parent is shown.
        bool IsEquipped(MeshRenderer part)
        {
            for (var node = part.transform; node != transform; node = node.parent)
                if (!node.gameObject.activeSelf) return false;
            return true;
        }

        void Equip(int outfit)
        {
            int head = outfit & 3, wand = (outfit >> 4) & 3;
            cloak = (outfit >> 2) & 3;
            for (int i = 0; i < styles.Length; i++)
            {
                var style = styles[i];
                style.hat.gameObject.SetActive(i == head);
                style.suit.gameObject.SetActive(i == cloak);
                if (style.cape) style.cape.gameObject.SetActive(i == cloak);
                if (style.scarf) style.scarf.gameObject.SetActive(i == cloak);
                style.staff.gameObject.SetActive(i == wand);
            }
            hat = styles[head].hat;
            staff = styles[wand].staff;
            jewel = styles[wand].jewel;
            cloth[0] = styles[cloak].cape;
            cloth[1] = styles[cloak].scarf;
        }

        void SetAppearance(bool veil, bool rage)
        {
            if (Detail || (veil == dimmed && rage == enlarged)) return;
            transform.localScale = normalScale * VisualScale(rage);
            appearance ??= new MaterialPropertyBlock();
            foreach (var part in surfaces)
            {
                bool eyes = part.transform == face;
                if (!eyes && dimmed == veil) continue;
                // Preserve the staff's glow settings. Opaque meshes revert to
                // their shared material when both overrides have expired.
                if (!veil && !(eyes && rage) && part.sharedMaterial.HasProperty("_Row"))
                {
                    part.SetPropertyBlock(null);
                    continue;
                }
                part.GetPropertyBlock(appearance);
                appearance.SetFloat("_Brightness",veil ? VeilBrightness : 1);
                if (eyes) appearance.SetFloat("_RageEyes",rage ? 1 : 0);
                part.SetPropertyBlock(appearance);
            }
            dimmed = veil;
            enlarged = rage;
        }

        // Source rotations are intrinsic XYZ radians in a right-handed local
        // frame. Reflecting X reverses the signs of Y and Z. The scarf's YXZ
        // order also uses this function because its X rotation is always 0.
        static Quaternion Pose(float x = 0, float y = 0, float z = 0)
        {
            float sx = Sin(x*.5f), sy = Sin(-y*.5f), sz = Sin(-z*.5f);
            float cx = Cos(x*.5f), cy = Cos(y*.5f), cz = Cos(z*.5f);
            return new Quaternion(sx*cy*cz + cx*sy*sz, cx*sy*cz - sx*cy*sz,
                cx*cy*sz + sx*sy*cz, cx*cy*cz - sx*sy*sz);
        }

        void AnimateCloak(float a, float w)
        {
            if (cloak == NoCloak) return;
            if (cloak == 1 || cloak == 3)
            {
                bool north = cloak == 3;
                cloth[0].localRotation = Pose(
                    (north ? .069f : .108f) + (.025f+.051f*w)*Sin(1.33f*a) + w*(north ? .18f : .36f),
                    (.045f+.076f*w)*Cos(.71f*a), (.026f+.036f*w)*Sin(.87f*a));
                return;
            }
            for (int i = 0; i < 2; ++i)
                cloth[i].localRotation = Pose(0, -.56f-i*.4f+.13f*Cos(a*.75f+i)-w*.5f,
                    1.51f+i*.38f+.12f*Sin(a*1.28f+i)-w*.25f);
        }

        // Keep the original material and any per-part glow or tint overrides
        // intact for a replay, respawn or interrupted preview.
        sealed class FadingPart
        {
            readonly MeshRenderer renderer;
            readonly Material[] original;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly MaterialPropertyBlock saved;

            public FadingPart(MeshRenderer part)
            {
                renderer = part;
                if (part.HasPropertyBlock())
                {
                    saved = new MaterialPropertyBlock();
                    part.GetPropertyBlock(saved);
                    part.GetPropertyBlock(block);
                }
                if (!part.sharedMaterial.HasProperty("_Row")) return;
                original = part.sharedMaterials;
                part.sharedMaterials = MageParts.Shared.Fade(original[0]);
            }

            public void Fade(float opacity)
            {
                block.SetFloat("_Opacity",opacity);
                renderer.SetPropertyBlock(block);
            }

            public void Restore()
            {
                if (original != null) renderer.sharedMaterials = original;
                renderer.SetPropertyBlock(saved);
            }
        }

        void SetDying(bool value)
        {
            dying = value;
            if (value)
            {
                afterimages?.Clear();
                attack = 0;
                hatSocket = hat.localPosition;
                hatIndex = hat.GetSiblingIndex();
                // Detach without snapping out of the last running or casting pose.
                dropStart = body.localPosition + body.localRotation*hatSocket;
                dropRotation = body.localRotation*hat.localRotation;
                hat.SetParent(transform,false);
                hatFloor = (.015f-transform.position.y)/transform.localScale.y
                    - hat.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
                var parts = System.Array.FindAll(surfaces,part => !part.transform.IsChildOf(hat));
                fadingParts = System.Array.ConvertAll(parts,part => new FadingPart(part));
            }
            else
            {
                foreach (var part in fadingParts) part.Restore();
                fadingParts = null;
                hat.SetParent(body,false);
                hat.SetSiblingIndex(hatIndex);
                hat.localPosition = hatSocket;
                body.gameObject.SetActive(true);
                foreach (var foot in feet) foot.gameObject.SetActive(true);
            }
        }

        internal static float HatFall(float progress) => Clamp01((progress-.085f)/.42f);

        void AnimateDeath(float t)
        {
            float opacity = 1-SmoothStep(0,1,(t-.035f)/.435f);
            bool visible = opacity > .001f;
            body.gameObject.SetActive(visible);
            foreach (var foot in feet) foot.gameObject.SetActive(visible);
            if (visible)
                foreach (var part in fadingParts) part.Fade(opacity);

            // Accelerate downwards from the actual height of the hat. The brim
            // tilts in flight, rebounds once and settles level on the floor.
            float fall = HatFall(t);
            float bounce = Clamp01((t-.505f)/.115f);
            float lift = 4*bounce*(1-bounce);
            var position = dropStart;
            position.y = Lerp(dropStart.y,hatFloor,fall*fall)+.085f*lift;
            hat.localPosition = position;
            hat.localRotation = Quaternion.Slerp(dropRotation,Quaternion.identity,fall)
                * Pose(0,0,.15f*Sin(PI*fall)-.055f*lift);
        }

        public void Cast() => attack = 1;

        // Death spans the caller's full delay, from impact (0) to rest (1).
        public void Tick(float t, float dt, float speed = 0, float air = 0, float death = -1f,
            bool accelerated = false, bool veiled = false, bool rage = false)
        {
            if (dying != (death >= 0)) SetDying(death >= 0);
            if (!dying) SetAppearance(veiled,rage);
            if (shadow) shadow.localPosition = Vector3.up * ((.032f-transform.position.y)/transform.localScale.y);
            if (dying)
            {
                AnimateDeath(death);
                return;
            }
            float a = t*2.7f + IdlePhase, w = Min(1, speed/5), step = Sin(stride);
            stride += dt * (2+w*12);
            attack = Max(0, attack-dt*3.4f);
            float power = Sin(attack*PI);
            body.localPosition = restBody + Vector3.up * (.015f*Sin(a)+w*.045f*Abs(step));
            body.localRotation = Pose(w*.11f+power*.18f, 0, .022f*Sin(a*.51f)+step*w*.068f);
            for (int i = 0; i < 2; ++i)
            {
                float sign = i == 0 ? -1 : 1;
                feet[i].localRotation = Pose(sign*(.62f*w*step+air*.45f), sign*.19f);
                var pos = feet[i].localPosition;
                pos.y = (i == 0 ? leftFoot : rightFoot) + w*.066f*Max(0,step*sign);
                feet[i].localPosition = pos;
            }
            AnimateCloak(a,w);
            arm.localRotation = Pose(-.18f+.1f*Sin(a)+step*w*.55f);
            staff.localRotation = Pose(.38f+.063f*Cos(a)-w*.16f*step+power*.74f, 0, -.09f+.034f*Sin(a)-.14f*power);
            hat.localRotation = Pose(-.075f+.03f*Cos(a)+w*Abs(step)*.047f, 0, -.066f+.026f*Sin(a+.3f)-.04f*step*w);
            face.localScale = Vector3.Scale(restFaceScale, new Vector3(1, .99f-.95f*Pow(Max(0,Sin(.57f*a)),260), 1));
            jewel.localRotation = Pose(0,t*1.8f);
            var stone = jewel.localPosition;
            stone.y = restJewels[Outfit >> 4]+.046f*Cos(a);
            jewel.localPosition = stone;
            if (!Detail)
            {
                if (accelerated) afterimages ??= new MageAfterimages(this,surfaces);
                afterimages?.Tick(dt, accelerated, veiled ? VeilBrightness : 1, rage);
            }
        }

        internal void ClearEffects()
        {
            if (dying) SetDying(false);
            SetAppearance(false,false);
            afterimages?.Clear();
        }

        void OnDisable() => afterimages?.Clear();

        void OnDestroy()
        {
            if (afterimages != null) afterimages.Dispose();
        }
    }
}
