using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SpellBrawl
{
    // One authored preview per character keeps its idle pose between selections.
    public sealed class DressingRoom : MonoBehaviour
    {
        [SerializeField] MeshRenderer softFocus;
        [SerializeField] ArenaView backdrop;
        [SerializeField] MageModel[] previews;
        float[] floorY;
        Camera view;
        Pose pose;
        float near, far, focalLength;
        Color background;
        UniversalAdditionalCameraData pipeline;
        CameraOverrideOption previousColor;
        bool visible = true;
        public MageModel Hero { get; private set; }

        internal void Bind(Camera camera)
        {
            view = camera;
            pose = new Pose(view.transform.position, view.transform.rotation);
            backdrop.Bind(view);
            // Only the menu copies opaque scenery. Restore the camera's
            // original URP setting whenever this room gives way to Battle.
            if (view.TryGetComponent(out pipeline))
            {
                previousColor = pipeline.requiresColorOption;
                pipeline.requiresColorTexture = true;
                softFocus.enabled = true;
            }
            var shade = new MaterialPropertyBlock();
            shade.SetFloat("_MenuShade",1);
            foreach (var part in backdrop.GetComponentsInChildren<MeshRenderer>())
                part.SetPropertyBlock(shade);
            near = view.nearClipPlane;
            far = view.farClipPlane;
            focalLength = view.focalLength;
            background = view.backgroundColor;
            floorY ??= System.Array.ConvertAll(previews, preview => preview.transform.localPosition.y);
            foreach (var preview in previews) preview.gameObject.SetActive(false);
            Hero = null;
        }

        internal void Open()
        {
            view.transform.SetPositionAndRotation(pose.position, pose.rotation);
            view.nearClipPlane = near;
            view.farClipPlane = far;
            view.backgroundColor = background;
            view.usePhysicalProperties = true;
            view.focalLength = focalLength;
            view.ResetProjectionMatrix();
            gameObject.SetActive(true);
            if (pipeline) pipeline.requiresColorTexture = true;
        }

        internal void Close()
        {
            if (pipeline) pipeline.requiresColorOption = previousColor;
            gameObject.SetActive(false);
        }

        public void Cast() => Hero?.Cast();

        public void SetVisible(bool visible)
        {
            if (this.visible == visible) return;
            this.visible = visible;
            if (Hero) Hero.gameObject.SetActive(visible);
        }

        public void Tick(float time, float dt, int color, int clothes, float yaw, float speed = 0, float death = -1,
            float air = 0, float deathDuration = 3)
        {
            backdrop.Tick(time,24);

            // Keep the framing through lobby, draft and settings, even if the
            // viewport changes while the character is hidden.
            float scale = Mathf.Min(.91f, view.aspect * .5f) / (8f / 9f);
            float fov = Camera.FocalLengthToFieldOfView(focalLength * scale, view.sensorSize.y);
            var projection = Matrix4x4.Perspective(fov, view.aspect, near, far);
            projection.m02 = 2 * view.lensShift.x;
            projection.m12 = 2 * view.lensShift.y;
            view.projectionMatrix = projection;
            if (!visible) return;
            (clothes,color) = OutfitCode.Resolve(clothes);
            int index = OutfitCode.Character(clothes)-1;
            if (Hero != previews[index])
            {
                if (Hero) Hero.gameObject.SetActive(false);
                Hero = previews[index];
                Hero.gameObject.SetActive(true);
            }
            if (Hero.Outfit != clothes || Hero.Skin != color) Hero.Configure(color, clothes, false);

            air = Mathf.Clamp01(air);
            var position = Hero.transform.localPosition;
            position.y = floorY[index] + .38f * air;
            Hero.transform.localPosition = position;
            Hero.transform.rotation = Quaternion.Euler(0, 180 - yaw * Mathf.Rad2Deg, 0);
            Hero.Tick(time, dt, speed, air, death, deathDuration:deathDuration);
        }
    }
}
