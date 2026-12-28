using System;
using UnityEngine;

namespace SpellBrawl
{
    // Baked local poses. Each frame is held whole for one exposure at 12 Hz.
    public sealed class HeroMotion : ScriptableObject
    {
        [Serializable] public sealed class Bone
        {
            public string name;
            public int parent;
            public Vector3 position;
        }

        [Serializable] public sealed class Frame
        {
            public Vector3 root;
            public Quaternion[] rotations;
        }

        [Serializable] public sealed class Clip
        {
            public string name;
            public int fps;
            public Frame[] frames;
        }

        public int spine;
        public Bone[] bones;
        public Clip[] clips;
    }
}
