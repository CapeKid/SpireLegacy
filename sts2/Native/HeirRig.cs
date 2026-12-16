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
    private readonly record struct WeightRegion(Part Part, Vector2[] Outline);
    private const int Cell = 362;
    private const int Grid = 32;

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

    // Traced on the idle drawings. The gear and head keep one transform across their
    // silhouettes, with a narrow blend at the grips, neckline and cape attachment.
    private static readonly Dictionary<string, WeightRegion[]> WeightRegions = new()
    {
        ["knight"] =
        [
            new(Part.Head, [new(135,196),new(127,151),new(166,103),new(218,104),new(242,152),new(234,196),new(213,219),new(163,214)]),
            new(Part.Cape, [new(67,193),new(101,191),new(143,199),new(147,214),new(110,227),new(72,247)]),
            new(Part.Weapon, [new(206,234),new(290,226),new(293,250),new(246,265),new(221,278)]),
            new(Part.Focus, [new(100,225),new(136,209),new(167,238),new(158,278),new(132,301),new(101,279)])
        ],
        ["mage"] =
        [
            new(Part.Head, [new(96,207),new(113,153),new(167,112),new(212,120),new(244,171),new(240,207),new(212,229),new(166,227)]),
            new(Part.Cape, [new(65,216),new(112,211),new(150,219),new(184,235),new(170,251),new(129,241),new(100,278),new(65,273)]),
            new(Part.Weapon, [new(242,210),new(242,153),new(280,136),new(301,149),new(300,179),new(267,219),new(251,260),new(240,315),new(220,312),new(222,290)])
        ],
        ["ranger"] =
        [
            new(Part.Head, [new(123,159),new(147,121),new(156,97),new(200,103),new(248,146),new(245,199),new(222,227),new(174,224),new(130,207)]),
            new(Part.Cape, [new(72,237),new(132,211),new(155,218),new(159,238),new(136,269),new(110,288),new(71,280)]),
            new(Part.Weapon, [new(248,181),new(277,167),new(291,191),new(291,236),new(275,263),new(247,301),new(219,306),new(218,290),new(246,266),new(256,220)])
        ]
    };

    // Victory uses the held drawing. Its shoulders and equipment sit in different
    // places from idle, so the arm and cloth pivots are traced on that frame.
    private static readonly Dictionary<string, (Bind[] Bones, WeightRegion[] Regions)> VictoryBindings = new()
    {
        ["knight"] = (
        [
            new(Part.Torso, null, new(188,268), new(180,219), 30),
            new(Part.Head, Part.Torso, new(178,207), new(163,131), 49),
            new(Part.Cape, Part.Torso, new(154,206), new(77,228), 24),
            new(Part.FrontArm, Part.Torso, new(206,209), new(235,175), 20),
            new(Part.BackArm, Part.Torso, new(153,226), new(134,263), 24),
            new(Part.FrontBoot, null, new(145,298), new(228,303), 34)
        ],
        [
            new(Part.Head, [new(113,191),new(113,144),new(136,105),new(204,113),new(222,156),new(220,199),new(196,215),new(137,209)]),
            new(Part.Cape, [new(65,198),new(106,195),new(151,196),new(157,211),new(111,236),new(65,255)]),
            new(Part.FrontArm, [new(211,174),new(220,143),new(251,91),new(288,93),new(289,125),new(258,175),new(237,198)]),
            new(Part.BackArm, [new(98,241),new(126,222),new(165,238),new(166,274),new(132,315),new(96,294)]),
            new(Part.FrontBoot, [new(117,285),new(247,285),new(254,322),new(108,322)])
        ]),
        ["mage"] = (
        [
            new(Part.Torso, null, new(179,270), new(185,232), 29),
            new(Part.Head, Part.Torso, new(185,228), new(177,159), 45),
            new(Part.Cape, Part.Torso, new(156,229), new(91,247), 21),
            new(Part.FrontArm, Part.Torso, new(216,244), new(242,245), 15),
            new(Part.BackArm, Part.Torso, new(156,236), new(124,179), 19),
            new(Part.FrontBoot, null, new(132,314), new(225,323), 29)
        ],
        [
            new(Part.Head, [new(136,163),new(146,130),new(174,113),new(213,132),new(240,164),new(240,201),new(225,230),new(179,232),new(143,209)]),
            new(Part.Cape, [new(74,221),new(122,215),new(159,223),new(168,240),new(147,260),new(74,270)]),
            new(Part.BackArm, [new(102,158),new(138,151),new(149,181),new(174,217),new(167,239),new(146,225),new(114,198)]),
            new(Part.FrontArm, [new(228,220),new(229,154),new(265,138),new(286,148),new(284,185),new(264,221),new(253,284),new(237,327),new(225,323),new(228,273)]),
            new(Part.FrontBoot, [new(119,301),new(221,301),new(228,343),new(108,343)])
        ]),
        ["ranger"] = (
        [
            new(Part.Torso, null, new(174,260), new(177,218), 28),
            new(Part.Head, Part.Torso, new(178,206), new(170,142), 43),
            new(Part.Cape, Part.Torso, new(151,225), new(86,262), 24),
            new(Part.FrontArm, Part.Torso, new(205,220), new(239,163), 16),
            new(Part.BackArm, Part.Torso, new(146,214), new(108,158), 17),
            new(Part.FrontBoot, null, new(126,311), new(239,314), 29)
        ],
        [
            new(Part.Head, [new(123,151),new(134,117),new(154,102),new(188,103),new(219,126),new(222,163),new(214,205),new(187,220),new(142,209)]),
            new(Part.Cape, [new(69,241),new(126,225),new(152,214),new(171,232),new(142,272),new(103,291),new(64,280)]),
            new(Part.BackArm, [new(88,150),new(107,136),new(126,142),new(135,169),new(158,201),new(153,220),new(128,219),new(98,185)]),
            new(Part.FrontArm, [new(195,82),new(210,79),new(220,108),new(243,131),new(262,156),new(264,204),new(252,241),new(234,247),new(224,225),new(216,204),new(225,164),new(220,138),new(193,116)]),
            new(Part.FrontBoot, [new(116,292),new(245,292),new(250,335),new(110,335)])
        ])
    };

    private static readonly Dictionary<(string ClassId, int Frame), ImageTexture> RestTextures = new();
    private readonly Dictionary<Part, Joint> joints = new();
    private Polygon2D mesh = null!;
    internal int BoneCount => mesh.GetBoneCount();
    internal float GestureAngle => joints[Part.FrontArm].Bone.RotationDegrees;

    internal float ClothAngle => joints[Part.Cape].Bone.RotationDegrees;

    internal static HeirRig? Create(string classId, Texture2D strip, int foot, ShaderMaterial material, int frame = 0)
    {
        if (strip.GetHeight() != Cell || strip.GetWidth() < (frame + 1) * Cell)
            return null;
        var (binding, regions) = frame == 0
            ? (Bindings[classId], WeightRegions[classId])
            : VictoryBindings[classId];

        var key = (classId, frame);
        if (!RestTextures.TryGetValue(key, out var restTexture) || !GodotObject.IsInstanceValid(restTexture))
        {
            using var pixels = strip.GetImage();
            if (pixels is null || pixels.IsEmpty()) return null;
            using var cell = pixels.GetRegion(new Rect2I(frame * Cell, 0, Cell, Cell));
            restTexture = ImageTexture.CreateFromImage(cell);
            RestTextures[key] = restTexture;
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
        var weights = BindWeights(binding, regions, vertices);
        for (var i = 0; i < binding.Length; i++)
            rig.mesh.AddBone(skeleton.GetPathTo(rig.joints[binding[i].Part].Bone), weights[i]);
        rig.AddChild(rig.mesh);
        return rig;
    }

    private static float[][] BindWeights(Bind[] bindings, WeightRegion[] regions, List<Vector2> vertices)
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

            foreach (var region in regions)
            {
                if (!Geometry2D.IsPointInPolygon(vertex, region.Outline)) continue;
                var edge = float.MaxValue;
                for (var corner = 0; corner < region.Outline.Length; corner++)
                {
                    var a = region.Outline[corner];
                    var b = region.Outline[(corner + 1) % region.Outline.Length];
                    edge = Math.Min(edge, vertex.DistanceTo(Geometry2D.GetClosestPointToSegment(vertex, a, b)));
                }
                var coverage = Mathf.SmoothStep(0f, 1f, Math.Min(edge / 11f, 1f));
                for (var part = 0; part < bindings.Length; part++)
                    weights[part][i] = Mathf.Lerp(weights[part][i], bindings[part].Part == region.Part ? 1f : 0f, coverage);
            }
        }
        return weights;
    }

    internal void Animate(float phase, float weight)
    {
        var breath = Mathf.Sin(phase * Mathf.Tau) * weight;
        var shift = Mathf.Sin(phase * Mathf.Tau * .5f) * weight;
        var cloth = Mathf.Sin(phase * Mathf.Tau - .8f) * weight;
        Bend(Part.Torso, 1.8f * shift, new(2f * shift, -4.5f * breath));
        Bend(Part.Head, 2.2f * breath - shift);
        Bend(Part.Cape, 8f * cloth);
        Bend(Part.FrontArm, -3f * breath);
        Bend(Part.BackArm, 2.5f * breath);
        Bend(Part.FrontThigh, 1.8f * shift);
        Bend(Part.BackThigh, 1.8f * shift);
        Bend(Part.FrontBoot, -1.8f * shift, new(.4f * shift, .7f * shift));
        Bend(Part.BackBoot, -1.8f * shift, new(-.4f * shift, -.7f * shift));
    }

    internal void AnimateVictory(float phase, float weight)
    {
        var breath = Mathf.Sin(phase * Mathf.Tau) * weight;
        var cloth = Mathf.Sin(phase * Mathf.Tau - .5f) * weight;
        Bend(Part.Torso, .9f * breath, new(0, -4.5f * breath));
        Bend(Part.Head, -1.5f * breath);
        Bend(Part.Cape, 15f * cloth);
        Bend(Part.FrontArm, -4f * breath);
        Bend(Part.BackArm, 3f * breath);
    }

    private void Bend(Part part, float degrees, Vector2 offset = default)
    {
        var joint = joints[part];
        joint.Bone.RotationDegrees = degrees;
        joint.Bone.Position = joint.Rest + offset;
    }

}
