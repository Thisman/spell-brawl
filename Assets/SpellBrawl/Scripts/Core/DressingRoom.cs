using UnityEngine;

namespace SpellBrawl
{
    // One authored preview per colour keeps its idle pose between selections.
    public sealed class DressingRoom : MonoBehaviour
    {
        [SerializeField] GameObject platform;
        [SerializeField] MageModel[] previews;
        Camera view;
        Pose pose;
        float near, far, focalLength;
        Color background;
        public MageModel Hero { get; private set; }

        internal void Bind(Camera camera)
        {
            view = camera;
            pose = new Pose(view.transform.position, view.transform.rotation);
            near = view.nearClipPlane;
            far = view.farClipPlane;
            focalLength = view.focalLength;
            background = view.backgroundColor;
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
        }

        public void Cast() => Hero?.Cast();

        public void SetVisible(bool visible)
        {
            if (platform.activeSelf == visible) return;
            platform.SetActive(visible);
            if (Hero) Hero.gameObject.SetActive(visible);
        }

        public void Tick(float time, float dt, int color, int clothes, float yaw, float speed = 0, float death = -1)
        {
            if (!platform.activeSelf) return;
            if (color < 0 || color >= previews.Length) color = 0;
            if (clothes < 0 || clothes >= 64) clothes = 0;
            if (Hero != previews[color])
            {
                if (Hero) Hero.gameObject.SetActive(false);
                Hero = previews[color];
                Hero.gameObject.SetActive(true);
            }
            if (Hero.Outfit != clothes || Hero.Skin != color) Hero.Configure(color, clothes, false);

            // The authored lens frames the 16:9 layout. Keep the platform on
            // the same screen anchor as the window changes proportions.
            float scale = Mathf.Min(.91f, view.aspect * .5f) / (8f / 9f);
            float fov = Camera.FocalLengthToFieldOfView(focalLength * scale, view.sensorSize.y);
            var projection = Matrix4x4.Perspective(fov, view.aspect, near, far);
            projection.m02 = 2 * view.lensShift.x;
            projection.m12 = 2 * view.lensShift.y;
            view.projectionMatrix = projection;
            Hero.transform.rotation = Quaternion.Euler(0, 180 - yaw * Mathf.Rad2Deg, 0);
            Hero.Tick(time, dt, speed, death: death);
        }
    }
}
