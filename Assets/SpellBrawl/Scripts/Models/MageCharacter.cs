using UnityEngine;

namespace SpellBrawl
{
    public sealed class MageCharacter : MonoBehaviour
    {
        [SerializeField] internal SkinnedMeshRenderer surface;
        [SerializeField] internal Transform[] bones;
        [SerializeField] internal HeroMotion motion;

        internal void Pose(HeroMotion.Frame frame, HeroMotion.Frame strike = null)
        {
            bones[0].localPosition = frame.root;
            for (int i = 0; i < bones.Length; ++i)
            {
                // In the baked hierarchy both leg branches precede the spine.
                var sample = strike != null && i >= motion.spine ? strike : frame;
                bones[i].localRotation = sample.rotations[i];
            }
        }
    }
}
