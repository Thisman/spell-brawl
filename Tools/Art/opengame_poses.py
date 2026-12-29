"""Bake OpenGame humanoid poses in Unity coordinates. Requires Python 3 and NumPy.

Run python Tools/Art/opengame_poses.py --fetch to download and verify local inputs
with curl. Then run opengame_mesh.py in Blender and run this script with --mesh
to fit ground contacts to the final meshes. Omit --mesh to preview source poses.
Use --only Morrow Pebble with either command for an incremental build.
The Unity importer consumes Logs/OpenGame/<name>.poses.json.

OpenGame originals are licensed for use in a game. Keep source files local.
https://github.com/opengamehq/game-character-database/blob/main/LICENSE.md
"""

import argparse
import hashlib
import json
import struct
import subprocess
from functools import cache
from pathlib import Path

import numpy as np


LOGS = Path(__file__).resolve().parents[2] / "Logs"
ROSTER = Path(__file__).with_name("opengame_roster.json")
# SHA-256 checksums for the base and animated GLB. The first 16 hexadecimal
# characters of the base hash identify the model in the official catalogue.
SOURCES = {
    "Lotti": ("bd73ac12536ede15d1060b179070d72905b9cc57cb83d9aac1a574977c54eb96",
              "f34e9261de73334c082462252adeffbda66460d7bb798fc1d5182419dd77adcb"),
    "Cannoli": ("4c7a7502bd315331d3810f63d44448c8fd59dc5a9e12b3acbf6819d00e45bbb7",
                "b6e749f1a1b157e61713cba65209b67cad0a55e0797ace4c2f138c216e5ae468"),
    "Grimhay": ("49ddf1562533c1061196ca88ef12589eceac1fa221a645ea45dc8c67089111ab",
                "3b35571d19b16cdc6f238332bfefa00058689cf499f9041674985779d01a6bb5"),
    "Pixelia": ("f28577f789e75cc2110060ce870a823b1bcc2cb4d648e366883651a826e113d3",
                "5dfbb24a568df16ac0999f46871205a6b3b62f0274bf035de67276c03e4472dc"),
    "Morrow": ("210e05e6886b37ee41247900aea8232aad52c6451a30a726f9fa3af2d9c77276",
               "6891240482c1efbfd1011c411bc8793b46c7b1992cd99ec893080225926a2bed"),
    "Pebble": ("87f261eb5203ed8a7438d52d8e0de74d9d7d7891c73000bce5f137a7fe10004d",
               "4eb837c7e45745f24fb57a46634829083f737793304984c337a35e7534742f84"),
    "Otto": ("dba4f2a3fbb4d449bbc9335115e461925f5d0c8d01924490608a85f284c4c966",
             "101eb9863661b1b5618aa4bb489b7881f39abc2121c6404c11d78a66c9b9cb1c"),
    "Pippik": ("1cb123b9c4fb7fb0021be6ba9a47d8c9af1de4d486e9c9b75341a8840a853af4",
               "2314ddb662eaed356ee34a40e71fa6c782bc5a1a929effbc59b813d42b9d9d14"),
    "Vulkrel": ("0f61dc3364ae8ccf34830f23bc41d0b5d9566ec608f38aaedb6a4b782057ceb3",
                "34a330ab249a7f9fb7645c8293eb6d04dd2fd3922ba5de2d4c838a5a17a170d5"),
    "Kiki": ("9226972273c136ecee23045a332cc749261d1c01e68a40bbef292af87411b2a6",
             "3e930d23e324df2c2e3700b60c038b1e58af1bcb5bea7714093a7956acffd98d"),
    "Crankbox": ("cd4682069ec2e3e5189536a215575187d3e87ab03539a164ae86f61027448a9a",
                 "737534675d1517a861485aabd830b812694859956f84205475821d53b350114f"),
    "Cedric": ("d442296a34ff5f82e6c5cf222010aa4e5852264515f247f5feb39689a3c9c7ad",
               "2a37c7f66e9384140ce4c2b3ebf38cd0424127c5a36a4083892cf6dfa2b10c91"),
    "Nora": ("ca1d1ee9f5f7889c9c485a38be40a0d24c45dfc301db19ef23814e3eb1208f92",
             "30879a979cd1c7c5e05743126bd054fa461f5d7e735115d64f2d1bb397cdef3e"),
    "Haruto": ("360caaa7e68559cb4bbf1babe99de1a301a4c1b4329592efbf4c0a558a4dd29d",
               "6b98da7cd8f06430d3e1d18ad863ef747f37645507dae6b71a1a35b8cd17b609"),
    "Kheper": ("775e9b12666a0f64fd8fcfafdf6e2c18a25a0f01e79611aaddc174dafcdbdb27",
               "202c71d342da7ce5b63eb4a9862eb1f46505769937bff7ffd2ff17d31379e6a4"),
    "Orin": ("ddc040f15a081450fc33d61068b1b0efa02e1b57c7a8573edc562d856b052f53",
             "c71ba32c40e7d9257c1c6b7e41c431f11a84fcc45d1d75b5b194999f910fc106"),
    "Pietro": ("8078b09c297b9341bb2aa30b6e3ded96f08e49b30c9aa3015322fa178d207299",
               "d228943431e2239c80d4f8abaf9bc736054f98f93a47e60cbf751b2fd6d0f6d1"),
    "Grubba": ("446f6001185268e7804b0dbee44c6663e2126573955afa47bf5f4ac70135b3ab",
               "d445d68033b1cfd9dbd97cc74ad9a77f2d7603ac2fd04fe41d8ae49dff61ac19"),
    "Tovan": ("e97a393d9739bc965086a126daeead0f10aab9b0d8ce670e461d86a501ca9e6a",
              "5d0293e89f138fd702ac2714319f0e65e453983ccfed9f653048894fdf3cb56c"),
    "Hamish": ("49f16d69b2561f1d356c030ef575209410c4c0a009ef7d2dfa24df2739aec411",
               "8699fd36f045efc59d499544c6e07310a7b826f10b9950fc7b6060afdd14ab8e"),
    "Mirell": ("8f0378af78eb3ee2b42e901e9fb9f29c2b3310c89859d23b32a329c90a3cc54c",
               "19e01e4b9f61851b80dabf57bb85eb31c94c668b4133bcb0b253652106f4fdc9"),
    "Buzzy": ("3330fb59bd03db05df22daf9321bfe9531b5934a25214963707cf5990a14b411",
              "aaa27eacc495fb4aa1330d0d4982fa666ab0af4f9ec4b41752e49f731f66bd59"),
    "Pippa": ("3c5b0d87b0f63aa233b6d0f82afc3d8b25c05c972a5d3d9178542d4067a0eaa6",
              "bc68fe83de389f5eb6836b1f507dd88213e17bfb08c5c759569c818425d395ea"),
    "Gaspard": ("bb561933524a27011861a8f2030cd324a76b5937ce788f5f05275976c95c9b16",
                "96c017f05faeacc4ceac02754d6dfe884666a1fa2d5a73dc5e628522db5dce19"),
    "Chamomile": ("30115f150b6145426877e806a348b8d5246073c00949ca71fe1152ba87242b0b",
                  "ccbbe098ea86b859b8c8342993fa1d0a039b7f1f594ba31d7d89146f6354ae1d"),
    "Mochi": ("af8f8a0f475a32d43c497c032d573e2935497a2f653a82a04cda049f7791fd87",
              "677439bce780bde4534e5b7382b4acf65fd587723b5846adba95a443f41b2f55"),
}
# Four existing meshes used older base models from the GitHub catalogue.
ANIMATED_REVISIONS = {
    "Lotti": "9607ec2da18b1b96",
    "Cannoli": "8899ac2a74c5680b",
    "Grimhay": "61f24bc6b8564feb",
    "Pixelia": "5515f84ce9856ab8",
}
FPS = 12
CLIPS = (
    ("Idle", "neutral_idle", True),
    ("Run", "standard_run", True),
    ("Jump", "jump", False),
    ("Attack", "magic_1h_forward", False),
    ("Death", "standing_death", False),
    ("Dance", "silly_dance", True),
)
IDENTITY = np.array([0., 0., 0., 1.])
MIRROR = np.array([-1., 1., 1.])


def verify_sources(heroes, fetch):
    base = "https://characters.opengame.io/p/"
    for name, slug, _ in heroes:
        original, animated = SOURCES[name]
        revision = ANIMATED_REVISIONS.get(name, original[:16])
        for suffix, relative, checksum in (
            (".glb", f"{slug}.{original[:16]}.glb?via=api", original),
            (".animated.glb", f"{slug}/animated.{revision}.532483b7f8a8a54c.glb?via=api", animated),
        ):
            path = LOGS / f"og-{slug}{suffix}"
            missing = not path.exists()
            if fetch and missing:
                print(f"Downloading {name}{suffix}", flush=True)
                data = subprocess.check_output(["curl", "--fail", "--silent", "--show-error",
                                                "--retry", "2", "--max-time", "180", base + relative])
            else:
                data = path.read_bytes()
            if hashlib.sha256(data).hexdigest() != checksum:
                raise ValueError(f"{path}: SHA-256 mismatch, expected {checksum}")
            if missing:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
    print(f"Verified SHA-256 of {2 * len(heroes)} OpenGame source files.", flush=True)


class Model:
    """The uncompressed OpenGame GLB layout, including interleaved skin weights."""

    def __init__(self, path):
        data = path.read_bytes()
        magic, version, length, size, kind = struct.unpack_from("<4sIII4s", data)
        if (magic, version, length, kind) != (b"glTF", 2, len(data), b"JSON"):
            raise ValueError(f"Expected a glTF 2.0 binary file: {path}")
        self.doc = json.loads(data[20:20 + size])
        self.data = memoryview(data)[28 + size:]
        self.nodes = self.doc["nodes"]
        self.skin, = self.doc["skins"]
        self.joints = self.skin["joints"]
        self.parents = {child: i for i, node in enumerate(self.nodes)
                        for child in node.get("children", [])}
        self.names = [self.name(i) for i in self.joints]
        if len(set(self.names)) != len(self.names) or self.names[0] != "Hips":
            raise ValueError(f"Unexpected skeleton in {path}")

    def name(self, index):
        return self.nodes[index]["name"].removeprefix("mixamorig:")

    def array(self, index):
        a = self.doc["accessors"][index]
        view = self.doc["bufferViews"][a["bufferView"]]
        dtype = np.dtype({5121: "u1", 5122: "<i2", 5123: "<u2", 5126: "<f4"}[a["componentType"]])
        columns = {"SCALAR": 1, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        values = np.ndarray((a["count"], columns), dtype=dtype, buffer=self.data,
                            offset=view.get("byteOffset", 0) + a.get("byteOffset", 0),
                            strides=(view.get("byteStride", columns * dtype.itemsize), dtype.itemsize))
        if a.get("normalized"):
            return np.maximum(-1, values.astype(float) / np.iinfo(dtype).max)
        return values


def unit(q):
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def inverse(q):
    return q * [-1., -1., -1., 1.]


def mul(a, b):
    x, y, z, w = np.moveaxis(a, -1, 0)
    i, j, k, s = np.moveaxis(b, -1, 0)
    return np.stack((w*i + x*s + y*k - z*j, w*j - x*k + y*s + z*i,
                     w*k + x*j - y*i + z*s, w*s - x*i - y*j - z*k), axis=-1)


def matrices(q):
    x, y, z, w = np.moveaxis(q, -1, 0)
    return np.stack((1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w),
                     2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w),
                     2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)),
                    axis=-1).reshape(*q.shape[:-1], 3, 3)


def sample(model, sampler, times):
    keys = model.array(sampler["input"])[:, 0]
    values = unit(model.array(sampler["output"]).astype(float))
    i = np.clip(np.searchsorted(keys, times, side="right") - 1, 0, len(keys) - 1)
    mode = sampler.get("interpolation", "LINEAR")
    if mode == "STEP" or len(keys) == 1:
        return values[i]
    if mode != "LINEAR":
        raise ValueError(f"Unsupported quaternion interpolation {mode}")
    i = np.minimum(i, len(keys) - 2)
    t = np.clip((times - keys[i]) / (keys[i + 1] - keys[i]), 0, 1)[:, None]
    a, b = values[i], values[i + 1]
    dot = (a*b).sum(axis=1, keepdims=True)
    b = np.where(dot < 0, -b, b)
    # Slerp each glTF rotation on its shortest arc, including constant segments.
    angle = np.arccos(np.clip(abs(dot), 0, 1))
    angle = np.maximum(1e-8, angle)
    return unit(a * np.sin(angle * (1-t)) + b * np.sin(angle * t))


def vector(value):
    return dict(zip("xyzw", np.round(value, 7).tolist()))


class Skeleton:
    def __init__(self, base, height):
        self.names = base.names
        self.parents = [-1] + [base.joints.index(base.parents[k]) for k in base.joints[1:]]
        if any(p >= i for i, p in enumerate(self.parents)):
            raise ValueError("Joints must follow their parents")

        # Use the same POSITION bounds as the mesh exporter. Animated downloads
        # can differ slightly from the original mesh, especially around fingers.
        attrs = base.doc["meshes"][0]["primitives"][0]["attributes"]
        bounds = base.doc["accessors"][attrs["POSITION"]]
        floor = np.array([0, bounds["min"][1], 0])
        self.scale = height / (bounds["max"][1] - floor[1])
        positions = (base.array(attrs["POSITION"]) - floor) * self.scale * MIRROR
        self.vertices = np.column_stack((positions, np.ones(len(positions)))).astype("f4")
        self.weights = base.array(attrs["WEIGHTS_0"]).astype("f4")
        self.weights /= self.weights.sum(axis=1, keepdims=True)
        self.indices = base.array(attrs["JOINTS_0"]).astype(np.intp)
        inverse_bind = base.array(base.skin["inverseBindMatrices"]).astype(float)
        bind = np.linalg.inv(inverse_bind.reshape(-1, 4, 4).transpose(0, 2, 1))
        self.bind = (bind[:, :3, 3] - floor) * self.scale * MIRROR
        self.local = self.bind.copy()
        self.local[1:] -= self.bind[self.parents[1:]]

        # World-space bind orientations include the armature's X rotation.
        @cache
        def rest(i):
            local = unit(np.asarray(base.nodes[i].get("rotation", IDENTITY)))
            return mul(rest(base.parents[i]), local) if i in base.parents else local

        self.before = np.array([rest(base.parents[i]) for i in base.joints])
        self.after = np.array([rest(i) for i in base.joints])
        if not np.allclose(matrices(self.after), unit(bind[:, :3, :3]), atol=2e-5):
            raise ValueError("Bind rotations disagree with inverse bind matrices")

    def use_mesh(self, path):
        # Match ground contact against the same simplified geometry as the game.
        # Only the vertex section is needed, before triangles and baked colour.
        with path.open("rb") as stream:
            magic, count, _, groups = struct.unpack("<4siii", stream.read(16))
            if magic != b"SBG1":
                raise ValueError(f"{path}: unsupported mesh format")
            names = [stream.read(stream.read(1)[0]).decode("ascii") for _ in range(groups)]
            vertices = np.fromfile(stream, [("pos", "<f4", 3), ("ids", "u1", 4),
                                           ("weights", "<f4", 4)], count=count)
        if len(vertices) != count or not np.allclose(vertices["weights"].sum(axis=1), 1):
            raise ValueError(f"{path}: incomplete or invalid skin weights")
        self.vertices = np.column_stack((vertices["pos"], np.ones(count, dtype="f4")))
        self.weights = vertices["weights"].copy()
        self.indices = np.array([self.names.index(n) for n in names], dtype=np.intp)[vertices["ids"]]

    def bake(self, model, animation, loop):
        samplers = animation["samplers"]
        duration = max(model.array(s["input"])[-1, 0] for s in samplers)
        times = np.linspace(0, duration, round(duration * FPS) + int(not loop), endpoint=not loop)
        channels = {model.name(c["target"]["node"]): samplers[c["sampler"]]
                    for c in animation["channels"] if c["target"]["path"] == "rotation"}
        # Root translation (including the original jump arc) belongs to gameplay.
        # Rotate the local axes into the identity-bind frame of the Unity rig.
        rotations = np.stack([sample(model, channels[name], times) for name in self.names], axis=1)
        rotations = unit(mul(mul(self.before, rotations), inverse(self.after)))
        rotations *= [1, -1, -1, 1]  # Reflect the X axis, preserving +Z forward.
        rotations *= np.where(rotations[:, :, 3:] < 0, -1, 1)
        return rotations

    def ground(self, rotations):
        # Evaluate skinning on the source vertices so planted boots and a fallen
        # body touch the ground even on characters with unusually large heads.
        local = matrices(rotations)
        world = local.copy()
        joints = np.zeros(rotations.shape[:2] + (3,))
        for i, parent in enumerate(self.parents[1:], 1):
            joints[:, i] = joints[:, parent] + world[:, parent] @ self.local[i]
            world[:, i] = world[:, parent] @ local[:, i]
        rows = world[:, :, 1, :]
        offset = joints[:, :, 1] - np.sum(rows * self.bind, axis=2)
        skin = np.concatenate((rows, offset[:, :, None]), axis=2).astype("f4")
        roots = np.tile(self.bind[0], (len(rotations), 1))
        for i, transform in enumerate(skin):
            y = np.einsum("vjk,vj,vk->v", transform[self.indices], self.weights, self.vertices)
            roots[i, 1] = -float(y.min())
        return roots


def export(name, slug, height, use_mesh):
    base = Model(LOGS / f"og-{slug}.glb")
    motion = Model(LOGS / f"og-{slug}.animated.glb")
    rig = Skeleton(base, height)
    if use_mesh:
        rig.use_mesh(LOGS / "OpenGame" / f"{name}.mesh")
    if set(motion.names) != set(rig.names):
        raise ValueError(f"{name}: incompatible skeleton")
    for joint in motion.joints[1:]:
        parent = rig.parents[rig.names.index(motion.name(joint))]
        if motion.name(motion.parents[joint]) != rig.names[parent]:
            raise ValueError(f"{name}: incompatible parent of {motion.name(joint)}")
    bones = [dict(name=n, parent=p, position=vector(v))
             for n, p, v in zip(rig.names, rig.parents, rig.local)]
    animations = {a["name"]: a for a in motion.doc["animations"]}
    clips = []
    for label, source, loop in CLIPS:
        rotations = rig.bake(motion, animations[source], loop)
        roots = rig.ground(rotations)
        if label == "Jump":
            # The knees tuck between take-off and landing. Grounding the toes
            # here would drag the pelvis down at the top of the gameplay arc.
            phase = np.linspace(0, 1, len(roots))
            air = (phase >= .36) & (phase <= .62)
            roots[air, 1] = np.maximum(roots[air, 1], rig.bind[0, 1])
        frames = [dict(root=vector(root), rotations=[vector(q) for q in pose])
                  for root, pose in zip(roots, rotations)]
        clips.append(dict(name=label, fps=FPS, frames=frames))
    path = LOGS / "OpenGame" / f"{name}.poses.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(".json.tmp")
    temporary.write_text(json.dumps(dict(bones=bones, clips=clips), separators=(",", ":"), allow_nan=False),
                         encoding="utf-8")
    temporary.replace(path)
    print(f"{name}: {len(bones)} bones, scale {rig.scale:.8f}, "
          f"{[len(c['frames']) for c in clips]} poses", flush=True)


if __name__ == "__main__":
    roster = json.loads(ROSTER.read_text(encoding="utf-8-sig"))
    keys = [row["key"] for row in roster]
    if len(set(keys)) != len(keys) or set(keys) != SOURCES.keys():
        raise ValueError(f"{ROSTER}: expected one entry per verified source")
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--fetch", action="store_true", help="Fetch missing inputs and verify, without baking")
    mode.add_argument("--mesh", action="store_true", help="Ground the final Blender meshes")
    parser.add_argument("--only", metavar="Name", nargs="+", choices=keys,
                        help="Process only the specified roster keys")
    args = parser.parse_args()
    heroes = [(row["key"], row["slug"], row["height"]) for row in roster
              if not args.only or row["key"] in args.only]
    verify_sources(heroes, args.fetch)
    if not args.fetch:
        for hero in heroes:
            export(*hero, use_mesh=args.mesh)
