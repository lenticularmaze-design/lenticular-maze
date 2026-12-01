using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    // ---------------- Fans: the figures in the stadium crowds, and the meshes they're gathered into ----------------
    //
    // Every fan is a small smooth figure (tapered body, rounded shoulders, a head with hair, a
    // veil or a cap, arms with sleeves and hands) built here from rings and domes, not from
    // cylinders and cubes. Thousands of them are written straight into a few big meshes (one per
    // group of seats), and each vertex carries what the crowd shader ("Lenticular/Crowd", see
    // Resources/Crowd.shader) needs to move that fan on their own: a pivot, which way they face,
    // their own phase and variety, which part of them it is, and how they cheer.
    public static partial class MazeGeometry
    {
        // What a part of a fan is coloured from (each fan picks a swatch for each; -1 = the team's colour).
        const int FanShirt = 0, FanSkin = 1, FanHair = 2, FanLegs = 3, FanSleeve = 4, FanExtra = 5, FanTeam = 6, FanSlots = 7;
        static readonly Vector2 TeamUv = new Vector2(2f, 2f); // (the shader reads u above 1.5 as "the team's colour")

        // Parts, as the shader knows them.
        const float PartBody = 0f, PartArmL = 1f, PartArmR = 2f, PartFlag = 3f, PartScarf = 4f;
        // How a fan cheers.
        const int CheerCalm = 0, CheerClap = 1, CheerFist = 2, CheerArmsUp = 3, CheerFlag = 4, CheerScarf = 5;

        static readonly Vector3 FanShoulderL = new Vector3(-0.215f, 1.36f, 0f), FanShoulderR = new Vector3(0.215f, 1.36f, 0f);
        const float FanHandX = 0.25f, FanHandY = 0.8f; // where a hanging hand is

        /// <summary>One fan figure (or something they hold), in their own space: feet at the origin, facing +Z, arms hanging.</summary>
        sealed class FanTemplate
        {
            public Vector3[] v, n, pivot;
            public byte[] slot;
            public float[] part;
            public int[] tris;
        }

        /// <summary>Shapes a fan from rings and domes.</summary>
        sealed class FanShape
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(), _pivot = new List<Vector3>();
            readonly List<byte> _slot = new List<byte>();
            readonly List<float> _part = new List<float>();
            readonly List<int> _t = new List<int>();

            int Add(Vector3 p, Vector3 n, int slot, float part, Vector3 pivot)
            {
                _v.Add(p); _n.Add(n); _slot.Add((byte)slot); _part.Add(part); _pivot.Add(pivot);
                return _v.Count - 1;
            }

            // A triangle, wound to face the way its corners' normals point.
            void Tri(int a, int b, int c)
            {
                var f = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
                if (f.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(f, _n[a] + _n[b] + _n[c]) >= 0f) { _t.Add(a); _t.Add(b); _t.Add(c); }
                else { _t.Add(a); _t.Add(c); _t.Add(b); }
            }

            /// <summary>
            /// A tube of oval rings, one per height in y (centred at cx, cz; rx half-wide, rz
            /// half-deep), its skin leaning with the taper so it shades as one smooth form.
            /// capEnd closes the last ring (a hand, the end of a pole).
            /// </summary>
            public void Tube(float[] y, float[] cx, float[] rx, float[] rz, int sides, int slot, float part, Vector3 pivot, bool capEnd = false, float cz = 0f)
            {
                int rings = y.Length, first = _v.Count;
                for (int i = 0; i < rings; i++)
                {
                    int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, rings - 1);
                    float dy = y[i1] - y[i0], dr = ((rx[i1] + rz[i1]) - (rx[i0] + rz[i0])) * 0.5f;
                    for (int k = 0; k < sides; k++)
                    {
                        float a = k * Mathf.PI * 2f / sides, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        var radial = new Vector3(ca / Mathf.Max(rx[i], 1e-4f), 0f, sa / Mathf.Max(rz[i], 1e-4f)).normalized;
                        var nrm = (radial * Mathf.Abs(dy) + Vector3.up * (-dr * Mathf.Sign(dy))).normalized;
                        Add(new Vector3(cx[i] + ca * rx[i], y[i], cz + sa * rz[i]), nrm, slot, part, pivot);
                    }
                }
                for (int i = 0; i < rings - 1; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a = first + i * sides + k, b = first + i * sides + (k + 1) % sides, c = b + sides, d = a + sides;
                        Tri(a, b, c); Tri(a, c, d);
                    }
                if (!capEnd) return;
                int last = rings - 1;
                float along = Mathf.Sign(y[last] - y[last - 1]);
                int centre = Add(new Vector3(cx[last], y[last] + along * Mathf.Min(rx[last], rz[last]) * 0.5f, cz), Vector3.up * along, slot, part, pivot);
                for (int k = 0; k < sides; k++) Tri(centre, first + last * sides + k, first + last * sides + (k + 1) % sides);
            }

            /// <summary>An oval ball, or the band of one between two latitudes (a dome of hair, a cap).</summary>
            public void Ball(Vector3 c, Vector3 r, int lon, int lat, float latFrom, float latTo, int slot, float part, Vector3 pivot)
            {
                var start = new int[lat + 1];
                var len = new int[lat + 1];
                for (int j = 0; j <= lat; j++)
                {
                    float la = Mathf.Lerp(latFrom, latTo, j / (float)lat) * Mathf.Deg2Rad, cl = Mathf.Cos(la), sl = Mathf.Sin(la);
                    bool pole = cl < 1e-3f;
                    start[j] = _v.Count;
                    len[j] = pole ? 1 : lon;
                    for (int k = 0; k < len[j]; k++)
                    {
                        float lo = k * Mathf.PI * 2f / lon;
                        var d = pole ? new Vector3(0f, sl, 0f) : new Vector3(Mathf.Cos(lo) * cl, sl, Mathf.Sin(lo) * cl);
                        Add(c + Vector3.Scale(d, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, slot, part, pivot);
                    }
                }
                for (int j = 0; j < lat; j++)
                {
                    if (len[j] == 1 && len[j + 1] == 1) continue;
                    for (int k = 0; k < lon; k++)
                    {
                        int a0 = start[j] + (len[j] == 1 ? 0 : k), a1 = start[j] + (len[j] == 1 ? 0 : (k + 1) % lon);
                        int b0 = start[j + 1] + (len[j + 1] == 1 ? 0 : k), b1 = start[j + 1] + (len[j + 1] == 1 ? 0 : (k + 1) % lon);
                        if (len[j] == 1) Tri(a0, b0, b1);
                        else if (len[j + 1] == 1) Tri(a0, a1, b0);
                        else { Tri(a0, a1, b1); Tri(a0, b1, b0); }
                    }
                }
            }

            /// <summary>A flat four-cornered piece seen from both sides (a cap's brim).</summary>
            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int slot, float part, Vector3 pivot)
            {
                var up = Vector3.Cross(b - a, d - a).normalized;
                foreach (float face in new[] { 1f, -1f })
                {
                    int i = Add(a, up * face, slot, part, pivot);
                    Add(b, up * face, slot, part, pivot); Add(c, up * face, slot, part, pivot); Add(d, up * face, slot, part, pivot);
                    Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
                }
            }

            /// <summary>
            /// An upright strip of cloth from x0 to x1 (in columns), seen from both sides. partAt
            /// gives each column's part number from how far along it is (a flag's cloth ripples
            /// more toward its free end).
            /// </summary>
            public void Cloth(float x0, float x1, float y0, float y1, float z, int cols, int slot, System.Func<float, float> partAt, Vector3 pivot)
            {
                foreach (float face in new[] { 1f, -1f })
                {
                    int first = _v.Count;
                    for (int i = 0; i <= cols; i++)
                    {
                        float f = i / (float)cols, x = Mathf.Lerp(x0, x1, f);
                        Add(new Vector3(x, y0, z), Vector3.forward * face, slot, partAt(f), pivot);
                        Add(new Vector3(x, y1, z), Vector3.forward * face, slot, partAt(f), pivot);
                    }
                    for (int i = 0; i < cols; i++)
                    {
                        int a = first + i * 2;
                        Tri(a, a + 2, a + 3); Tri(a, a + 3, a + 1);
                    }
                }
            }

            public FanTemplate Done() => new FanTemplate
            {
                v = _v.ToArray(), n = _n.ToArray(), pivot = _pivot.ToArray(), slot = _slot.ToArray(), part = _part.ToArray(), tris = _t.ToArray(),
            };
        }

        static FanTemplate[] s_fanShapes, s_romanShapes;
        static FanTemplate s_fanFlag, s_fanScarf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFanShapes()
        {
            s_fanShapes = null;
            s_romanShapes = null;
            s_fanFlag = null;
            s_fanScarf = null;
        }

        /// <summary>Hair styles x builds: 0 short hair, 1 long hair, 2 a cap (modern) or a veil (Roman); slim then broad.</summary>
        const int FanShapeCount = 6;

        /// <summary>
        /// The fan figures (made once). Modern: trousers, a shirt with short sleeves, bare forearms.
        /// Roman: a long tunic to the shins (its skirt can be another colour: a toga over a tunic),
        /// bare arms. Both: a head, hair in three styles, hands.
        /// </summary>
        static FanTemplate[] FanShapes(bool roman)
        {
            ref FanTemplate[] cache = ref (roman ? ref s_romanShapes : ref s_fanShapes);
            if (cache != null) return cache;
            cache = new FanTemplate[FanShapeCount];
            for (int i = 0; i < FanShapeCount; i++)
            {
                int hair = i % 3;
                float w = i >= 3 ? 1.12f : 0.95f; // build
                var s = new FanShape();
                var feet = Vector3.zero;
                if (roman)
                {
                    // The tunic's skirt, then its body up over the shoulders to the neck.
                    s.Tube(new[] { 0.07f, 0.5f, 0.95f }, new[] { 0f, 0f, 0f }, new[] { 0.19f * w, 0.172f * w, 0.155f * w }, new[] { 0.15f * w, 0.135f * w, 0.112f * w }, 8, FanLegs, PartBody, feet);
                    s.Tube(new[] { 0.95f, 1.2f, 1.36f, 1.45f }, new[] { 0f, 0f, 0f, 0f }, new[] { 0.16f * w, 0.19f * w, 0.2f * w, 0.07f }, new[] { 0.116f * w, 0.124f * w, 0.104f * w, 0.065f }, 8, FanShirt, PartBody, feet);
                }
                else
                {
                    foreach (float side in new[] { -1f, 1f })
                        s.Tube(new[] { 0.03f, 0.86f }, new[] { side * 0.085f, side * 0.095f * w }, new[] { 0.06f, 0.088f * w }, new[] { 0.075f, 0.1f * w }, 5, FanLegs, PartBody, feet);
                    s.Tube(new[] { 0.84f, 1.02f, 1.26f, 1.4f, 1.47f }, new[] { 0f, 0f, 0f, 0f, 0f },
                        new[] { 0.165f * w, 0.152f * w, 0.185f * w, 0.2f * w, 0.07f }, new[] { 0.108f * w, 0.098f * w, 0.118f * w, 0.102f * w, 0.065f }, 8, FanShirt, PartBody, feet);
                }
                // Head; then hair: short, long down the back, or a cap with a brim (Roman: a veil over the head and shoulders).
                s.Ball(new Vector3(0f, 1.58f, 0.012f), new Vector3(0.105f, 0.125f, 0.115f), 7, 5, -90f, 90f, FanSkin, PartBody, feet);
                if (hair == 0) s.Ball(new Vector3(0f, 1.6f, -0.014f), new Vector3(0.114f, 0.128f, 0.124f), 7, 3, 8f, 90f, FanHair, PartBody, feet);
                else if (hair == 1) s.Ball(new Vector3(0f, 1.57f, -0.04f), new Vector3(0.122f, 0.16f, 0.118f), 7, 4, -42f, 90f, FanHair, PartBody, feet);
                else if (roman) s.Ball(new Vector3(0f, 1.55f, -0.035f), new Vector3(0.135f, 0.19f, 0.13f), 7, 4, -48f, 90f, FanExtra, PartBody, feet);
                else
                {
                    s.Ball(new Vector3(0f, 1.61f, -0.005f), new Vector3(0.116f, 0.115f, 0.126f), 7, 3, 12f, 90f, FanExtra, PartBody, feet);
                    s.Flat(new Vector3(-0.085f, 1.635f, 0.1f), new Vector3(0.085f, 1.635f, 0.1f), new Vector3(0.07f, 1.625f, 0.225f), new Vector3(-0.07f, 1.625f, 0.225f), FanExtra, PartBody, feet);
                }
                // Arms, hanging: a sleeve to above the elbow, then bare to the hand (the shader raises and waves them).
                foreach (float side in new[] { -1f, 1f })
                {
                    var shoulder = side < 0f ? FanShoulderL : FanShoulderR;
                    float part = side < 0f ? PartArmL : PartArmR;
                    // (Built upward and closed at the top: a rounded shoulder, with nothing to see into from above.)
                    s.Tube(new[] { 1.17f, 1.39f }, new[] { side * 0.24f, side * 0.222f }, new[] { 0.054f, 0.062f }, new[] { 0.056f, 0.064f }, 5, FanSleeve, part, shoulder, true);
                    s.Tube(new[] { 1.17f, FanHandY + 0.07f, FanHandY }, new[] { side * 0.24f, side * FanHandX, side * FanHandX }, new[] { 0.047f, 0.038f, 0.034f }, new[] { 0.049f, 0.04f, 0.04f }, 5, FanSkin, part, shoulder, true);
                }
                cache[i] = s.Done();
            }
            return cache;
        }

        /// <summary>A flag in the right hand, drawn as the arm hangs (the pole points down; raised, it points up): a pole and a cloth in the team's colour.</summary>
        static FanTemplate FanFlag()
        {
            if (s_fanFlag != null) return s_fanFlag;
            var s = new FanShape();
            float far = FanHandY - 1.05f;
            s.Tube(new[] { FanHandY + 0.08f, far }, new[] { FanHandX, FanHandX }, new[] { 0.014f, 0.014f }, new[] { 0.014f, 0.014f }, 4, FanExtra, PartFlag, FanShoulderR, true);
            s.Cloth(FanHandX + 0.014f, FanHandX + 0.56f, far + 0.01f, far + 0.37f, 0f, 3, FanTeam, f => PartFlag + 0.99f * f, FanShoulderR);
            return s_fanFlag = s.Done();
        }

        /// <summary>A scarf stretched between both raised hands, in the team's colour.</summary>
        static FanTemplate FanScarf()
        {
            if (s_fanScarf != null) return s_fanScarf;
            var s = new FanShape();
            s.Cloth(-0.29f, 0.29f, 1.86f, 2f, 0.1f, 2, FanTeam, f => PartScarf, new Vector3(0f, 1.36f, 0f));
            return s_fanScarf = s.Done();
        }

        /// <summary>One fan in a crowd: where they stand, what they look like and how they cheer.</summary>
        struct FanSpec
        {
            public int group, shape, cheer;
            public Vector3 pos;
            public Quaternion rot;
            public float scale, phase, variety;
            public bool flag, scarf;
            public int shirt, skin, hair, legs, sleeve, extra; // swatch numbers (-1 = the team's colour)
        }

        /// <summary>
        /// Write the fans into one mesh per group (each mesh's points are measured from its
        /// group's pivot). Every vertex carries its fan's pivot and facing (UV1) and their phase,
        /// variety, part and cheer (UV2) for the crowd shader.
        /// </summary>
        static Mesh[] BuildFanGroups(List<FanSpec> fans, Vector3[] pivots, bool roman)
        {
            var shapes = FanShapes(roman);
            var flag = FanFlag();
            var scarf = FanScarf();
            int groups = pivots.Length;
            var vCount = new int[groups];
            var tCount = new int[groups];
            foreach (var f in fans)
            {
                vCount[f.group] += shapes[f.shape].v.Length + (f.flag ? flag.v.Length : 0) + (f.scarf ? scarf.v.Length : 0);
                tCount[f.group] += shapes[f.shape].tris.Length + (f.flag ? flag.tris.Length : 0) + (f.scarf ? scarf.tris.Length : 0);
            }
            var v = new Vector3[groups][];
            var n = new Vector3[groups][];
            var uv = new Vector2[groups][];
            var a = new Vector4[groups][];
            var b = new Vector4[groups][];
            var t = new int[groups][];
            var vAt = new int[groups];
            var tAt = new int[groups];
            for (int g = 0; g < groups; g++)
            {
                v[g] = new Vector3[vCount[g]]; n[g] = new Vector3[vCount[g]]; uv[g] = new Vector2[vCount[g]];
                a[g] = new Vector4[vCount[g]]; b[g] = new Vector4[vCount[g]]; t[g] = new int[tCount[g]];
            }

            var uvOf = new Vector2[FanSlots];
            Vector2 Pick(int swatch) => swatch < 0 ? TeamUv : Swatch(swatch);
            foreach (var f in fans)
            {
                int g = f.group;
                uvOf[FanShirt] = Pick(f.shirt); uvOf[FanSkin] = Pick(f.skin); uvOf[FanHair] = Pick(f.hair); uvOf[FanLegs] = Pick(f.legs);
                uvOf[FanSleeve] = Pick(f.sleeve); uvOf[FanExtra] = Pick(f.extra); uvOf[FanTeam] = TeamUv;
                var at = f.pos - pivots[g];
                float yaw = f.rot.eulerAngles.y * Mathf.Deg2Rad;
                // The fan's turn as nine numbers, worked out once (there are hundreds of thousands of points to turn).
                var q = f.rot;
                float sc = f.scale;
                float xx = q.x * q.x, yy = q.y * q.y, zz = q.z * q.z, xy = q.x * q.y, xz = q.x * q.z, yz = q.y * q.z, wx = q.w * q.x, wy = q.w * q.y, wz = q.w * q.z;
                float m00 = 1f - 2f * (yy + zz), m01 = 2f * (xy - wz), m02 = 2f * (xz + wy);
                float m10 = 2f * (xy + wz), m11 = 1f - 2f * (xx + zz), m12 = 2f * (yz - wx);
                float m20 = 2f * (xz - wy), m21 = 2f * (yz + wx), m22 = 1f - 2f * (xx + yy);
                float phase = f.phase, variety = f.variety, cheer = f.cheer;
                void Write(FanTemplate tpl)
                {
                    int v0 = vAt[g];
                    var gv = v[g]; var gn = n[g]; var guv = uv[g]; var ga = a[g]; var gb = b[g];
                    var tv = tpl.v; var tn = tpl.n; var tp = tpl.pivot; var slot = tpl.slot; var part = tpl.part;
                    for (int i = 0; i < tv.Length; i++)
                    {
                        int k = v0 + i;
                        var p = tv[i];
                        gv[k] = new Vector3(at.x + (m00 * p.x + m01 * p.y + m02 * p.z) * sc, at.y + (m10 * p.x + m11 * p.y + m12 * p.z) * sc, at.z + (m20 * p.x + m21 * p.y + m22 * p.z) * sc);
                        p = tn[i];
                        gn[k] = new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z);
                        guv[k] = uvOf[slot[i]];
                        p = tp[i];
                        ga[k] = new Vector4(at.x + (m00 * p.x + m01 * p.y + m02 * p.z) * sc, at.y + (m10 * p.x + m11 * p.y + m12 * p.z) * sc, at.z + (m20 * p.x + m21 * p.y + m22 * p.z) * sc, yaw);
                        gb[k] = new Vector4(phase, variety, part[i], cheer);
                    }
                    var gt = t[g];
                    int t0 = tAt[g];
                    for (int i = 0; i < tpl.tris.Length; i++) gt[t0 + i] = v0 + tpl.tris[i];
                    vAt[g] += tpl.v.Length;
                    tAt[g] += tpl.tris.Length;
                }
                Write(shapes[f.shape]);
                if (f.flag) Write(flag);
                if (f.scarf) Write(scarf);
            }

            var meshes = new Mesh[groups];
            for (int g = 0; g < groups; g++)
            {
                var mesh = new Mesh { name = "FanGroup" };
                if (vCount[g] > 65000) mesh.indexFormat = IndexFormat.UInt32;
                if (vCount[g] > 0)
                {
                    mesh.SetVertices(v[g]);
                    mesh.SetNormals(n[g]);
                    mesh.SetUVs(0, uv[g]);
                    mesh.SetUVs(1, a[g]);
                    mesh.SetUVs(2, b[g]);
                    mesh.SetTriangles(t[g], 0, false);
                    mesh.RecalculateBounds();
                    // Room for the fans to hop, raise their arms and wave flags without being culled.
                    var bounds = mesh.bounds;
                    bounds.Expand(new Vector3(1.6f, 3f, 1.6f));
                    mesh.bounds = bounds;
                    mesh.UploadMeshData(true); // (never read again: free the copy in memory)
                }
                meshes[g] = mesh;
            }
            return meshes;
        }

        /// <summary>
        /// A crowd's material: the fans' swatches, lit softly (Colosseum, Raceway) or in toon bands
        /// (The Pitch). Each dimension's crowd gets its own copy (see PlaceFanGroups), in its colour.
        /// </summary>
        public static Material CrowdMaterial(string name, Texture2D swatches, bool toon, Shader fallback)
        {
            var shader = Shader.Find("Lenticular/Crowd");
            var m = new Material(shader != null ? shader : fallback) { name = name };
            m.SetTexture("_BaseMap", swatches);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Toon", toon ? 1f : 0f);
            return m;
        }

        /// <summary>
        /// Put a crowd into a dimension: one object per group of fans, all drawn with this
        /// dimension's own copy of the crowd material, which <see cref="CrowdCheer"/> keeps in the
        /// dimension's colour (from teamColour) and drives (the roar, the wave).
        /// </summary>
        static void PlaceFanGroups(Transform parent, Mesh[] groups, Vector3[] pivots, Material crowd, Material teamColour, int layer)
        {
            var root = new GameObject("Crowd") { layer = layer }.transform;
            root.SetParent(parent, false);
            var mat = new Material(crowd) { name = crowd.name + " (dimension)" };
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] == null || groups[i].vertexCount == 0) continue;
                var go = new GameObject("Fans") { layer = layer };
                go.transform.SetParent(root, false);
                go.transform.localPosition = pivots[i];
                go.AddComponent<MeshFilter>().sharedMesh = groups[i];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            root.gameObject.AddComponent<CrowdCheer>().Setup(mat, teamColour);
        }
    }
}
