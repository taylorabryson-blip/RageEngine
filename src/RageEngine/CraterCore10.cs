// Rage Engine 1.0 - the geometry of a procedural chunk. Pure maths (no engine calls), so the build server can run the
// real thing on a test head (test/CraterTest). Tuned on renders first: tools/gore10.
//   1  his triangles round the wound are split fine, so the edge of the hole is smooth on a low-poly body
//   2  they're cut along a lumpy bowl: what's outside stays on him, what's inside is the piece that comes off
//   3  the edge of the cut is walked, and the hole is closed from that edge inwards: torn skin and fat, then on a head
//      a shelf of bare skull, its broken edge, and the brain; on a body, meat with the bone in it
// If the edge can't be closed (layered coats, open cloth), nothing is cut at all.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RageEngine
{
    internal static class CraterCore10
    {
        internal sealed class Cut
        {
            public List<int>[] keep, gone;                                              // per submesh
            public readonly List<Vector3> capV = new List<Vector3>(); public readonly List<Vector2> capU = new List<Vector2>(); public readonly List<int> capT = new List<int>();
            public float edge; public bool closed, patched; public List<Vector3> rim; public int pieces;
        }

        // value noise -1..1
        static float H(int i, int j, int k, int s)
        {
            unchecked
            {
                uint n = (uint)(i * 374761393 + j * 668265263 + k * 2147483647 + s * 1274126177);
                n = (n ^ (n >> 13)) * 1274126177u; return ((n ^ (n >> 16)) & 0xffffff) / 16777215f * 2f - 1f;
            }
        }
        internal static float Noise(float x, float y, float z, int s)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y), k = (int)Math.Floor(z); float a = x - i, b = y - j, c = z - k;
            a = a * a * (3f - 2f * a); b = b * b * (3f - 2f * b); c = c * c * (3f - 2f * c); float r = 0f;
            for (int u = 0; u < 2; u++) for (int v = 0; v < 2; v++) for (int w = 0; w < 2; w++)
                r += H(i + u, j + v, k + w, s) * (u == 1 ? a : 1f - a) * (v == 1 ? b : 1f - b) * (w == 1 ? c : 1f - c);
            return r;
        }
        static float Len(Vector3 v) => (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        static Vector3 Nrm(Vector3 v) { float l = Len(v); return l > 1e-12f ? v * (1f / l) : Vector3.zero; }
        static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        static Vector3 Mix(Vector3 a, Vector3 b, float t) => a * (1f - t) + b * t;
        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        // rows of the closing surface: v (texture), how far in from the edge, how deep (metres when small, else share of D)
        static readonly float[,] Head = { { 0, 0, 0 }, { .03f, .02f, .0012f }, { .075f, .055f, .0035f }, { .12f, .10f, .0048f }, { .2f, .2f, .0050f }, { .3f, .31f, .0052f }, { .41f, .40f, .0054f }, { .44f, .415f, .0075f }, { .5f, .43f, .012f }, { .545f, .45f, .016f }, { .6f, .52f, .66f }, { .7f, .64f, .84f }, { .8f, .77f, .95f }, { .9f, .89f, 1f }, { 1, 1, 1 } };
        static readonly float[,] Meat = { { 0, 0, 0 }, { .03f, .03f, .10f }, { .08f, .08f, .24f }, { .17f, .17f, .42f }, { .3f, .3f, .62f }, { .45f, .45f, .8f }, { .6f, .6f, .92f }, { .75f, .75f, .98f }, { .88f, .88f, 1f }, { 1, 1, 1 } };

        /// world: vertex positions (grows as lerp adds vertices). lerp(a, b, t): makes the vertex between two others.
        internal static Cut Run(List<Vector3> world, Func<int, int, float, int> lerp, List<int>[] tris, Vector3 P, Vector3 outward, float R, float D, int seed, bool head, bool cap)
        {
            outward = Nrm(outward); float rs = (R * R + D * D) / (2f * D); Vector3 C = P - outward * (D - rs); float reach = rs * 1.3f, h = R / 4.5f;
            float F(Vector3 x)
            {
                Vector3 d = x - C; float l = Len(d); Vector3 q = d * (1f / (l + 1e-9f));
                return l - rs * (1f + .20f * Noise(q.x * 2.1f + 7f, q.y * 2.1f + 7f, q.z * 2.1f + 7f, seed) + .10f * Noise(q.x * 5.3f + 3f, q.y * 5.3f + 3f, q.z * 5.3f + 3f, seed + 5));
            }
            float SegD(Vector3 a, Vector3 b) { Vector3 ab = b - a; float t = Math.Min(1f, Math.Max(0f, Dot(C - a, ab) / (Dot(ab, ab) + 1e-12f))); return Len(a + ab * t - C); }

            var res = new Cut { keep = new List<int>[tris.Length], gone = new List<int>[tris.Length] };
            var near = new List<int>[tris.Length]; bool any = false;
            for (int sm = 0; sm < tris.Length; sm++)
            {
                var T = tris[sm]; var k = res.keep[sm] = new List<int>(T.Count + 256); var n = near[sm] = new List<int>(); res.gone[sm] = new List<int>();
                for (int i = 0; i + 2 < T.Count; i += 3)
                {
                    Vector3 a = world[T[i]], b = world[T[i + 1]], c = world[T[i + 2]]; Vector3 m = (a + b + c) * (1f / 3f);
                    float rad = Math.Max(Len(a - m), Math.Max(Len(b - m), Len(c - m)));
                    var dst = Len(m - C) - rad < reach ? n : k; dst.Add(T[i]); dst.Add(T[i + 1]); dst.Add(T[i + 2]); if (dst == n) any = true;
                }
            }
            if (!any) return null;

            // ---- 1: split (an edge is split for both its triangles, so nothing opens up)
            var mid = new Dictionary<long, int>();
            for (int pass = 0; pass < 5; pass++)
            {
                mid.Clear(); bool did = false;
                int Sp(int a, int b)
                {
                    long k = Key(a, b); if (mid.TryGetValue(k, out int m)) return m;
                    Vector3 A = world[a], B = world[b]; m = Len(A - B) > h && SegD(A, B) < reach ? lerp(Math.Min(a, b), Math.Max(a, b), .5f) : -1; mid[k] = m; return m;
                }
                for (int sm = 0; sm < near.Length; sm++)
                {
                    var T = near[sm]; var o = new List<int>(T.Count * 2);
                    void Add(int a, int b, int c) { o.Add(a); o.Add(b); o.Add(c); }
                    for (int i = 0; i < T.Count; i += 3)
                    {
                        int a = T[i], b = T[i + 1], c = T[i + 2], x = Sp(a, b), y = Sp(b, c), z = Sp(c, a), n = (x >= 0 ? 1 : 0) + (y >= 0 ? 1 : 0) + (z >= 0 ? 1 : 0);
                        if (n == 0) { Add(a, b, c); continue; }
                        did = true;
                        if (n == 3) { Add(a, x, z); Add(x, b, y); Add(z, y, c); Add(x, y, z); }
                        else if (n == 1) { if (x >= 0) { Add(a, x, c); Add(x, b, c); } else if (y >= 0) { Add(a, b, y); Add(a, y, c); } else { Add(a, b, z); Add(z, b, c); } }
                        else if (z < 0) { Add(x, b, y); Add(a, x, y); Add(a, y, c); }
                        else if (x < 0) { Add(y, c, z); Add(b, y, z); Add(b, z, a); }
                        else { Add(z, a, x); Add(c, z, x); Add(c, x, b); }
                    }
                    near[sm] = o;
                }
                if (!did) break;
            }

            // ---- 2: cut
            var fv = new Dictionary<int, float>(); var ec = new Dictionary<long, int>(); var seg = new List<int>(); int gone = 0;
            float V(int i) { if (!fv.TryGetValue(i, out float f)) fv[i] = f = F(world[i]); return f; }
            int X(int a, int b)
            {
                long k = Key(a, b); if (ec.TryGetValue(k, out int v)) return v;
                int lo = Math.Min(a, b), hi = Math.Max(a, b); float tl = 0f, th = 1f, fl = V(lo), fh = V(hi), t = .5f; bool pos = fl > 0f;
                for (int i = 0; i < 6; i++) { t = tl + (th - tl) * fl / (fl - fh); float g = F(Mix(world[lo], world[hi], t)); if (Math.Abs(g) < 1e-5f) break; if ((g > 0f) == pos) { tl = t; fl = g; } else { th = t; fh = g; } }
                return ec[k] = lerp(lo, hi, Math.Min(.999f, Math.Max(.001f, t)));
            }
            for (int sm = 0; sm < near.Length; sm++)
            {
                var T = near[sm]; var K = res.keep[sm]; var G = res.gone[sm];
                for (int i = 0; i < T.Count; i += 3)
                {
                    bool s0 = V(T[i]) > 0f, s1 = V(T[i + 1]) > 0f, s2 = V(T[i + 2]) > 0f;
                    if (s0 == s1 && s1 == s2) { var d = s0 ? K : G; d.Add(T[i]); d.Add(T[i + 1]); d.Add(T[i + 2]); if (!s0) gone++; continue; }
                    int o = s1 == s2 ? 0 : s0 == s2 ? 1 : 2; int a = T[i + o], b = T[i + (o + 1) % 3], c = T[i + (o + 2) % 3]; int p = X(a, b), q = X(a, c); bool sa = o == 0 ? s0 : o == 1 ? s1 : s2;
                    var A = sa ? K : G; var B = sa ? G : K; A.Add(a); A.Add(p); A.Add(q); B.Add(p); B.Add(b); B.Add(c); B.Add(p); B.Add(c); B.Add(q); seg.Add(p); seg.Add(q); gone++;
                }
            }
            if (gone == 0) return null;
            res.pieces = gone;
            if (!cap) { res.closed = true; return res; }

            // ---- 3: the edge (seam copies welded within 0.15 mm)
            const float W = .00015f; var grid = new Dictionary<long, List<int>>(); var wp = new List<Vector3>();
            long Cell(int x, int y, int z) => ((long)(x & 0x1fffff) << 42) | ((long)(y & 0x1fffff) << 21) | (long)(z & 0x1fffff);
            int Weld(int i)
            {
                Vector3 p = world[i] - P; int x = (int)Math.Floor(p.x / W), y = (int)Math.Floor(p.y / W), z = (int)Math.Floor(p.z / W);
                for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++) for (int c = -1; c < 2; c++) if (grid.TryGetValue(Cell(x + a, y + b, z + c), out var l)) foreach (int k in l) if (Len(wp[k] - world[i]) < W) return k;
                long key = Cell(x, y, z); if (!grid.TryGetValue(key, out var g)) grid[key] = g = new List<int>(); g.Add(wp.Count); wp.Add(world[i]); return wp.Count - 1;
            }
            var nb = new List<List<int>>(); float total = 0f;
            for (int i = 0; i < seg.Count; i += 2)
            {
                int a = Weld(seg[i]), b = Weld(seg[i + 1]); while (nb.Count < wp.Count) nb.Add(new List<int>());
                if (a == b || nb[a].Contains(b)) continue; nb[a].Add(b); nb[b].Add(a); total += Len(wp[a] - wp[b]);
            }
            var loops = new List<List<int>>(); var used = new HashSet<long>();
            int Next(int c) { foreach (int k in nb[c]) if (!used.Contains(Key(c, k))) return k; return -1; }
            for (int s = 0; s < nb.Count; s++)
                while (Next(s) >= 0)
                {
                    var lp = new List<int> { s }; var at = new Dictionary<int, int> { { s, 0 } };
                    for (; ; )
                    {
                        int c = lp[lp.Count - 1], k = Next(c); if (k < 0) break; used.Add(Key(c, k));
                        if (at.TryGetValue(k, out int i))
                        {
                            if (lp.Count - i >= 3) loops.Add(lp.GetRange(i, lp.Count - i));
                            for (int g = i + 1; g < lp.Count; g++) at.Remove(lp[g]); lp.RemoveRange(i + 1, lp.Count - i - 1);
                        }
                        else { at[k] = lp.Count; lp.Add(k); }
                    }
                    if (lp.Count >= 6 && Len(wp[lp[0]] - wp[lp[lp.Count - 1]]) < R * .4f) loops.Add(lp);
                }
            float Round(List<int> l) { float r = 0f; for (int i = 0; i < l.Count; i++) r += Len(wp[l[i]] - wp[l[i == 0 ? l.Count - 1 : i - 1]]); return r; }
            float sum = 0f; foreach (var l in loops) sum += Round(l);
            loops.Sort((a, b) => Round(b).CompareTo(Round(a)));
            res.edge = loops.Count > 0 ? Round(loops[0]) : 0f;
            if (res.edge < 3f * R || sum < .93f * total)
            {   // 1.1: clothes over skin, open cloth, odd head meshes - the edge isn't one clean ring. Take the outermost cut
                // point in every direction round the hole and hang the wound from those instead of skipping the chunk.
                res.rim = new List<Vector3>(); var rim = Rim(wp, P, outward, R, res.rim); if (rim == null) return res;
                res.patched = true; res.edge = Round(rim); Close(res, rim, wp, P, outward, R, D, seed, head, true); res.closed = true; return res;
            }
            for (int i = 0; i < loops.Count && i < 20; i++) if (i == 0 || Round(loops[i]) > .0015f) Close(res, loops[i], wp, P, outward, R, D, seed, head, i == 0);
            res.closed = true; return res;
        }

        static List<int> Rim(List<Vector3> wp, Vector3 P, Vector3 o, float R, List<Vector3> seen)
        {
            int N = Math.Min(84, Math.Max(40, (int)(R * 1500f))); var who = new int[N]; Vector3 ax = Math.Abs(o.y) < .9f ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0);
            Vector3 x = Nrm(new Vector3(ax.y * o.z - ax.z * o.y, ax.z * o.x - ax.x * o.z, ax.x * o.y - ax.y * o.x)), y = new Vector3(o.y * x.z - o.z * x.y, o.z * x.x - o.x * x.z, o.x * x.y - o.y * x.x);
            var rad = new float[N]; var hgt = new float[N]; var have = new bool[N]; int full = 0;
            for (int wi = 0; wi < wp.Count; wi++)
            {
                Vector3 d = wp[wi] - P; float h = Dot(d, o), a = Dot(d, x), b = Dot(d, y), r = (float)Math.Sqrt(a * a + b * b); if (h < -R * 1.4f || r < R * .25f) continue;     // the far side of him
                int k = (int)((Math.Atan2(b, a) / (2 * Math.PI) + 1.0) * N) % N; if (have[k] && hgt[k] >= h) continue; if (!have[k]) full++; have[k] = true; who[k] = wi; hgt[k] = h; rad[k] = r;
            }
            if (full < N / 3) return null;
            foreach (var w in wp)
            {   // for the test: every cut point you can see, not just the ones the rim went through
                Vector3 d = w - P; float a = Dot(d, x), b = Dot(d, y); int k = (int)((Math.Atan2(b, a) / (2 * Math.PI) + 1.0) * N) % N; if (have[k] && Dot(d, o) > hgt[k] - .003f && a * a + b * b > R * R * .0625f) seen.Add(w);
            }
            var l = new List<int>();
            for (int k = 0; k < N; k++)
            {
                if (have[k]) { l.Add(who[k]); continue; }
                float r = rad[k], h = hgt[k];
                if (!have[k]) { int a = 1, b = 1; while (!have[(k - a + N) % N]) a++; while (!have[(k + b) % N]) b++; if (a + b > N / 3) return null; float t = a / (float)(a + b); r = rad[(k - a + N) % N] * (1 - t) + rad[(k + b) % N] * t; h = hgt[(k - a + N) % N] * (1 - t) + hgt[(k + b) % N] * t; }
                double th = (k + .5) / N * 2 * Math.PI; l.Add(wp.Count); wp.Add(P + x * (r * (float)Math.Cos(th)) + y * (r * (float)Math.Sin(th)) + o * h);
            }
            return l;
        }

        static void Close(Cut res, List<int> loop, List<Vector3> wp, Vector3 P, Vector3 outward, float R, float D, int seed, bool head, bool main)
        {
            int n = loop.Count; var p = new Vector3[n]; Vector3 M = Vector3.zero; for (int i = 0; i < n; i++) { p[i] = wp[loop[i]]; M += p[i]; } M *= 1f / n;
            Vector3 ax = Vector3.zero; for (int i = 0; i < n; i++) { Vector3 a = p[i] - M, b = p[(i + 1) % n] - M; ax += new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
            ax = Nrm(ax); if (Dot(ax, outward) < 0f) { ax = ax * -1f; Array.Reverse(p); }
            var arc = new float[n]; float per = 0f; for (int i = 1; i < n; i++) arc[i] = per += Len(p[i] - p[i - 1]); per += Len(p[0] - p[n - 1]); per = Math.Max(per, 1e-6f);
            bool hd = head && main; var row = hd ? Head : Meat; int rows = row.GetLength(0); float hgt = main ? Math.Min(Math.Max(Dot(P - M, ax), 0f), R * .8f) : 0f, DD = main ? D : Math.Min(D * .4f, per * .12f);
            int b0 = res.capV.Count, w = n + 1;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i <= n; i++)
                {
                    float v = row[j, 0], rho = row[j, 1], dep = row[j, 2], u = i < n ? arc[i] / per : 1f, r = rho; double th = u * 2.0 * Math.PI; float cx = (float)Math.Cos(th), cy = (float)Math.Sin(th);
                    if (hd) { float e = 1f - Math.Min(Math.Abs(rho - .4f) / .4f, 1f); r += e * (.16f * Noise(cx * 1.6f, cy * 1.6f, .5f, seed + 9) + .07f * Noise(cx * 4.2f, cy * 4.2f, .5f, seed + 11)); }
                    r = Math.Min(1f, Math.Max(0f, r)); Vector3 q = p[i % n] * (1f - r) + M * r + ax * (hgt * (1f - (1f - r) * (1f - r)));
                    float d = hd && dep < .1f ? dep : dep * DD;
                    if (v > 0f && v < 1f)
                    {
                        float f = hd ? 95f : 70f, k = Noise((q.x - P.x) * f, (q.y - P.y) * f, (q.z - P.z) * f, seed + 3);
                        d += hd ? (v > .58f ? .0045f : .0009f) * k * Math.Min(1f, (1f - v) * 4f) : .0045f * k * Math.Min(1f, v * 5f) * Math.Min(1f, (1f - v) * 4f) * Math.Min(1f, DD / .02f);
                    }
                    res.capV.Add(q - ax * d); res.capU.Add(new Vector2(u, v));
                }
            // wound the way Unity shows: seen from outside him
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = b0 + j * w + i; res.capT.Add(a); res.capT.Add(a + 1); res.capT.Add(a + w + 1);
                    if (j < rows - 2) { res.capT.Add(a); res.capT.Add(a + w + 1); res.capT.Add(a + w); }
                }
        }
    }
}
