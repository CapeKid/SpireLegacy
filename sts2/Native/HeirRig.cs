using Godot;

namespace SpireLegacy;

/// <summary>Skins the original Heir artwork to an independent Godot skeleton for each actor.</summary>
internal sealed partial class HeirRig : Node2D
{
    private enum Part
    {
        Torso, Head, Cape, BackArm, BackHand, FrontArm, FrontHand, Weapon, Focus,
        BackThigh, BackBoot, FrontThigh, FrontBoot
    }

    private readonly record struct Bind(Part Part, Part? Parent, Vector2 Joint, Vector2 Tip, float Radius);
    private readonly record struct Joint(Bone2D Bone, Vector2 Rest);
    private const int Cell = 362;
    private const int Grid = 20;

    // Joint positions in the first idle cell, in the same order as the bone hierarchy.
    private static readonly Dictionary<string, Bind[]> Bindings = new()
    {
        ["knight"] =
        [
            new(Part.Torso, null, new(182,270), new(181,228), 27),
            new(Part.Head, Part.Torso, new(185,218), new(184,137), 50),
            new(Part.Cape, Part.Torso, new(147,211), new(82,230), 23),
            new(Part.BackArm, Part.Torso, new(151,224), new(139,246), 13),
            new(Part.BackHand, Part.BackArm, new(139,246), new(129,251), 11),
            new(Part.FrontArm, Part.Torso, new(201,231), new(204,245), 13),
            new(Part.FrontHand, Part.FrontArm, new(204,245), new(219,255), 11),
            new(Part.Weapon, Part.FrontHand, new(225,252), new(280,242), 16),
            new(Part.Focus, Part.BackHand, new(132,248), new(125,283), 29),
            new(Part.BackThigh, null, new(167,267), new(149,285), 12),
            new(Part.BackBoot, Part.BackThigh, new(149,285), new(128,306), 13),
            new(Part.FrontThigh, null, new(194,270), new(205,285), 13),
            new(Part.FrontBoot, Part.FrontThigh, new(205,285), new(220,305), 14)
        ],
        ["mage"] =
        [
            new(Part.Torso, null, new(172,273), new(173,236), 27),
            new(Part.Head, Part.Torso, new(173,229), new(168,147), 55),
            new(Part.Cape, Part.Torso, new(142,236), new(76,245), 20),
            new(Part.BackArm, Part.Torso, new(151,247), new(141,262), 14),
            new(Part.BackHand, Part.BackArm, new(141,262), new(130,279), 13),
            new(Part.FrontArm, Part.Torso, new(200,240), new(212,259), 15),
            new(Part.FrontHand, Part.FrontArm, new(212,259), new(239,254), 11),
            new(Part.Weapon, Part.FrontHand, new(237,250), new(271,154), 21),
            new(Part.Focus, Part.Weapon, new(228,275), new(227,307), 12),
            new(Part.BackThigh, null, new(156,280), new(141,303), 18),
            new(Part.BackBoot, Part.BackThigh, new(141,303), new(128,326), 14),
            new(Part.FrontThigh, null, new(192,279), new(201,305), 17),
            new(Part.FrontBoot, Part.FrontThigh, new(201,305), new(215,326), 15)
        ],
        ["ranger"] =
        [
            new(Part.Torso, null, new(175,267), new(180,224), 28),
            new(Part.Head, Part.Torso, new(176,222), new(177,134), 50),
            new(Part.Cape, Part.Torso, new(145,224), new(83,260), 24),
            new(Part.BackArm, Part.Torso, new(154,240), new(168,251), 13),
            new(Part.BackHand, Part.BackArm, new(168,251), new(182,260), 11),
            new(Part.FrontArm, Part.Torso, new(200,231), new(226,245), 13),
            new(Part.FrontHand, Part.FrontArm, new(226,245), new(252,254), 12),
            new(Part.Weapon, Part.FrontHand, new(254,251), new(269,178), 12),
            new(Part.Focus, Part.Weapon, new(248,263), new(225,305), 12),
            new(Part.BackThigh, null, new(158,267), new(147,290), 14),
            new(Part.BackBoot, Part.BackThigh, new(147,290), new(128,318), 15),
            new(Part.FrontThigh, null, new(195,270), new(206,296), 14),
            new(Part.FrontBoot, Part.FrontThigh, new(206,296), new(221,318), 16)
        ]
    };

    private static readonly Dictionary<string, ImageTexture> RestTextures = new();
    private readonly Dictionary<Part, Joint> joints = new();
    private Polygon2D mesh = null!;
    internal int BoneCount => mesh.GetBoneCount();
    internal float GestureAngle => joints[Part.FrontArm].Bone.RotationDegrees;

    internal static HeirRig? Create(string classId, Texture2D idleStrip, int foot, ShaderMaterial material)
    {
        if (!Bindings.TryGetValue(classId, out var binding) || idleStrip.GetHeight() != Cell || idleStrip.GetWidth() < Cell)
            return null;

        if (!RestTextures.TryGetValue(classId, out var restTexture) || !GodotObject.IsInstanceValid(restTexture))
        {
            using var pixels = idleStrip.GetImage();
            if (pixels is null || pixels.IsEmpty()) return null;
            using var cell = pixels.GetRegion(new Rect2I(0, 0, Cell, Cell));
            restTexture = ImageTexture.CreateFromImage(cell);
            RestTextures[classId] = restTexture;
        }

        var rig = new HeirRig { Name = "HeirRig" };
        var skeleton = new Skeleton2D { Name = "Bones", Position = new(-Cell / 2f, -foot) };
        rig.AddChild(skeleton);
        var origins = new Dictionary<Part, Vector2>();
        foreach (var part in binding)
        {
            var parent = part.Parent is { } previous ? (Node2D)rig.joints[previous].Bone : skeleton;
            var origin = part.Parent is { } parentPart ? origins[parentPart] : Vector2.Zero;
            var rest = part.Joint - origin;
            var bone = new Bone2D { Name = part.Part.ToString(), Position = rest, Rest = new Transform2D(0, rest) };
            bone.SetAutocalculateLengthAndAngle(false);
            bone.SetLength(part.Joint.DistanceTo(part.Tip));
            parent.AddChild(bone);
            origins.Add(part.Part, part.Joint);
            rig.joints.Add(part.Part, new(bone, rest));
        }

        // The first four vertices describe the perimeter. The rest are the indexed skin grid.
        var vertices = new List<Vector2> { Vector2.Zero, new(Cell, 0), new(Cell, Cell), new(0, Cell) };
        for (var y = 0; y <= Grid; y++)
            for (var x = 0; x <= Grid; x++)
                vertices.Add(new((float)x * Cell / Grid, (float)y * Cell / Grid));
        var faces = new Godot.Collections.Array();
        for (var y = 0; y < Grid; y++)
        {
            for (var x = 0; x < Grid; x++)
            {
                var a = 4 + y * (Grid + 1) + x;
                var b = a + Grid + 1;
                faces.Add(new int[] { a, a+1, b+1, b });
            }
        }

        rig.mesh = new Polygon2D
        {
            Name = "Skin", Position = skeleton.Position, Texture = restTexture, Material = material,
            Polygon = vertices.ToArray(), UV = vertices.ToArray(), Polygons = faces,
            InternalVertexCount = vertices.Count - 4, Skeleton = new NodePath("../Bones")
        };
        var weights = BindWeights(binding, vertices);
        for (var i = 0; i < binding.Length; i++)
            rig.mesh.AddBone(skeleton.GetPathTo(rig.joints[binding[i].Part].Bone), weights[i]);
        rig.AddChild(rig.mesh);
        return rig;
    }

    private static float[][] BindWeights(Bind[] bindings, List<Vector2> vertices)
    {
        var weights = bindings.Select(_ => new float[vertices.Count]).ToArray();
        for (var i = 0; i < vertices.Count; i++)
        {
            var vertex = vertices[i];
            var closest = bindings.Select((bind, index) =>
            {
                var length = bind.Tip - bind.Joint;
                var projection = Mathf.Clamp((vertex - bind.Joint).Dot(length) / length.LengthSquared(), 0f, 1f);
                var distance = vertex.DistanceTo(bind.Joint + length * projection) / bind.Radius;
                return (index, value: 1f / Mathf.Pow(.38f + distance, 5f));
            }).OrderByDescending(part => part.value).Take(4).ToArray();
            var sum = closest.Sum(part => part.value);
            foreach (var part in closest)
                weights[part.index][i] = part.value / sum;
        }
        return weights;
    }

    internal void Animate(bool celebrating, float progress)
    {
        var breath = Mathf.Sin(progress * Mathf.Tau);
        var victory = celebrating ? .65f + breath * .13f : 0f;
        Bend(Part.Torso, -3f * victory, new(0, breath * 2.5f - victory * 2f));
        Bend(Part.Head, 2f * breath);
        Bend(Part.Cape, 6f * breath);
        Bend(Part.FrontArm, -19f * victory);
        Bend(Part.Weapon, -11f * victory);
        Bend(Part.BackArm, -10f * victory);
    }

    private void Bend(Part part, float degrees, Vector2 offset = default)
    {
        var joint = joints[part];
        joint.Bone.RotationDegrees = degrees;
        joint.Bone.Position = joint.Rest + offset;
    }

}
