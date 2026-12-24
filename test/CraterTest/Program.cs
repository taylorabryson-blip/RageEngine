// Runs the mod's real chunk code on a test head and checks every hole is sealed. Results go to the ci-log branch for rendering.
using System; using System.Collections.Generic; using System.IO; using UnityEngine; using RageEngine;
static class P
{
    static int Main(string[] a)
    {
        using var r = new BinaryReader(File.OpenRead(a[0])); using var w = new BinaryWriter(File.Create(a[1]));
        int nv = r.ReadInt32(), nt = r.ReadInt32(), nc = r.ReadInt32(); var V = new Vector3[nv]; var U = new Vector2[nv]; var T = new List<int>();
        Vector3 R3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < nv; i++) V[i] = R3(); for (int i = 0; i < nv; i++) U[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < nt * 3; i++) T.Add(r.ReadInt32());
        int bad = 0, cut = 0; double ms = 0;
        for (int c = 0; c < nc; c++)
        {
            Vector3 at = R3(), o = R3(); float R = r.ReadSingle(), D = r.ReadSingle(); var v = new List<Vector3>(V); var u = new List<Vector2>(U);
            int L(int i, int j, float t) { v.Add(v[i] * (1 - t) + v[j] * t); u.Add(u[i] * (1 - t) + u[j] * t); return v.Count - 1; }
            var sw = System.Diagnostics.Stopwatch.StartNew(); var res = CraterCore10.Run(v, L, new[] { T }, at, o, R, D, c + 3, true, true); sw.Stop(); ms += sw.Elapsed.TotalMilliseconds;
            bool ok = res != null && res.closed; if (!ok) { Console.WriteLine($"case {c}: left whole (edge {(res == null ? 0 : res.edge):0.000})"); if (c < 6) bad++; } else
            {
                cut++; double open0 = Open(v, T), open1 = Open(v, res.keep[0], res.capV, res.capT); double face = 0; for (int i = 0; i < res.capT.Count; i += 3) face += Vector3.Dot(Cross(res.capV[res.capT[i + 1]] - res.capV[res.capT[i]], res.capV[res.capT[i + 2]] - res.capV[res.capT[i]]), o);
                Console.WriteLine($"case {c}: R {R * 100:0.0}cm verts +{v.Count - nv} cap {res.capV.Count} open edge before {open0 * 1000:0.0}mm after {open1 * 1000:0.0}mm facing {(face > 0 ? "out" : "IN")}"); if (res.patched) Console.WriteLine($"   patched rim, widest gap {Gap(v, nv, res) * 1000:0.0}mm"); if ((res.patched ? Gap(v, nv, res) > .006 : open1 - open0 > 0.015) || face <= 0) { bad++; Console.WriteLine("   ^ BAD"); }
            }
            if (c < 6) { w.Write(ok ? 1 : 0); if (ok) { w.Write(v.Count); foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } foreach (var p in u) { w.Write(p.x); w.Write(p.y); } foreach (var l in new[] { res.keep[0], res.gone[0] }) { w.Write(l.Count); foreach (int i in l) w.Write(i); } w.Write(res.capV.Count); foreach (var p in res.capV) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } foreach (var p in res.capU) { w.Write(p.x); w.Write(p.y); } w.Write(res.capT.Count); foreach (int i in res.capT) w.Write(i); } }
        }
        // 1.1: a layered head (cloth 6 mm outside the skin, with rips in it) - the kind that used to be skipped
        {
            var rnd = new System.Random(4); int fail = 0, patched = 0; double worst = 0; r.BaseStream.Position = 12 + nv * 20 + nt * 12; var c0 = V[0] * 0; foreach (var p in V) c0 = c0 + p * (1f / nv);
            var bv = new List<Vector3>(V); foreach (var p in V) bv.Add(p + (p - c0) * (.006f / (p - c0).magnitude)); var bt = new List<int>(T); for (int i = 0; i < T.Count; i += 3) if (rnd.NextDouble() > .06) { bt.Add(T[i] + nv); bt.Add(T[i + 1] + nv); bt.Add(T[i + 2] + nv); }
            for (int c = 0; c < nc; c++)
            {
                Vector3 at = R3(), o = R3(); float R = r.ReadSingle(), D = r.ReadSingle(); var v = new List<Vector3>(bv); var u = new List<Vector2>(U); u.AddRange(U); int L(int i, int j, float t) { v.Add(v[i] * (1 - t) + v[j] * t); u.Add(u[i] * (1 - t) + u[j] * t); return v.Count - 1; }
                var res = CraterCore10.Run(v, L, new[] { bt }, at, o, R, D, c + 3, true, true); if (res == null || !res.closed) { fail++; if (c < 6) w.Write(0); Console.WriteLine($"layered {c}: left whole"); continue; } if (c < 6) { w.Write(1); { w.Write(v.Count); foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } foreach (var p in u) { w.Write(p.x); w.Write(p.y); } foreach (var l in new[] { res.keep[0], res.gone[0] }) { w.Write(l.Count); foreach (int i in l) w.Write(i); } w.Write(res.capV.Count); foreach (var p in res.capV) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } foreach (var p in res.capU) { w.Write(p.x); w.Write(p.y); } w.Write(res.capT.Count); foreach (int i in res.capT) w.Write(i); } } if (res.patched) patched++;
                double face = 0; float far = 0; for (int i = 0; i < res.capT.Count; i += 3) face += Vector3.Dot(Cross(res.capV[res.capT[i + 1]] - res.capV[res.capT[i]], res.capV[res.capT[i + 2]] - res.capV[res.capT[i]]), o); foreach (var q in res.capV) far = Math.Max(far, (q - at).magnitude);
                double g = res.patched ? Gap(v, bv.Count, res) : 0; worst = Math.Max(worst, g); if (face <= 0 || far > R * 3.2f || g > .010) { bad++; Console.WriteLine($"layered {c}: BAD facing {face} gap {g * 1000:0.0}mm reach {far * 100:0.0}cm for R {R * 100:0.0}"); }
            }
            Console.WriteLine($"LAYERED TEST: {nc - fail}/{nc} cut ({patched} with a patched rim), widest gap {worst * 1000:0.0}mm"); if (fail > nc / 8) bad++;
        }
        Console.WriteLine($"CRATER TEST: {cut}/{nc} cut and sealed, {nc - cut} left whole, {bad} bad, {ms / nc:0.0} ms each"); return bad == 0 ? 0 : 1;
    }
    // patched rims: how far the outermost cut edge (the one you see) is from the wound's rim
    static double Gap(List<Vector3> v, int first, CraterCore10.Cut res)
    {
        double worst = 0; foreach (var i in res.rim) { double best = 1; foreach (var q in res.capV) best = Math.Min(best, (q - i).magnitude); worst = Math.Max(worst, best); } return worst;
    }
    static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    // total length of edges that only one triangle uses (welded): a hole shows up here
    static double Open(List<Vector3> v, List<int> t, List<Vector3> v2 = null, List<int> t2 = null)
    {
        var ids = new Dictionary<(int, int, int), int>(); var ps = new List<Vector3>(); const float W = .0002f;
        int Id(Vector3 p) { int x = (int)Math.Floor(p.x / W), y = (int)Math.Floor(p.y / W), z = (int)Math.Floor(p.z / W); for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++) for (int c = -1; c < 2; c++) if (ids.TryGetValue((x + a, y + b, z + c), out int k) && (ps[k] - p).sqrMagnitude < W * W) return k; ids[(x, y, z)] = ps.Count; ps.Add(p); return ps.Count - 1; }
        var e = new Dictionary<(int, int), int>(); void Add(List<Vector3> vv, List<int> tt) { var m = new Dictionary<int, int>(); int G(int i) { if (!m.TryGetValue(i, out int k)) m[i] = k = Id(vv[i]); return k; } for (int i = 0; i < tt.Count; i += 3) for (int j = 0; j < 3; j++) { int a = G(tt[i + j]), b = G(tt[i + (j + 1) % 3]); if (a == b) continue; var k = a < b ? (a, b) : (b, a); e[k] = e.GetValueOrDefault(k) + 1; } }
        Add(v, t); if (v2 != null) Add(v2, t2); double s = 0; foreach (var k in e) if (k.Value == 1) s += (ps[k.Key.Item1] - ps[k.Key.Item2]).magnitude; return s;
    }
}
