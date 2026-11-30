// MeshKit.cs — 구장 지오메트리 도구(웹 stadium/util.js 의 ribbon·capAt·boxAt + merge.js 정적 병합 대응)
// 재질별로 정점을 모아 마지막에 재질당 메시 하나로 만든다 → 드로우콜이 재질 수만큼만.
// 좌표 변환: 웹/시뮬은 +x = 3루. Unity 는 +x = 1루 → 모든 점을 P(phi, r, y) 로 만들 때 x 를 뒤집는다.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomerunKing.EditorTools
{
    public class MeshKit
    {
        class Buf { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); public bool shadows = true; }
        readonly Dictionary<Material, Buf> bufs = new Dictionary<Material, Buf>();
        readonly List<Material> order = new List<Material>();

        // 웹 좌표 각도 phi(중견수 0, 3루 쪽 +) · 반지름 r · 높이 y → Unity 위치
        public static Vector3 P(float phi, float r, float y) => new Vector3(-Mathf.Sin(phi) * r, y, Mathf.Cos(phi) * r);
        // 웹 좌표 (x, y, z) → Unity
        public static Vector3 W(float x, float y, float z) => new Vector3(-x, y, z);

        Buf B(Material m, bool shadows = true)
        {
            if (!bufs.TryGetValue(m, out var b)) { b = new Buf(); bufs[m] = b; order.Add(m); }
            if (!shadows) b.shadows = false;
            return b;
        }

        // 삼각형 하나: want 쪽을 앞면으로 (Unity 앞면 = Cross(b-a, c-a) 방향)
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 want, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            var B0 = B(m); var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, want) < 0) { var tv = b; b = c; c = tv; var tu = ub; ub = uc; uc = tu; }
            var nn = want.normalized; int k = B0.v.Count;
            B0.v.Add(a); B0.v.Add(b); B0.v.Add(c); B0.n.Add(nn); B0.n.Add(nn); B0.n.Add(nn); B0.uv.Add(ua); B0.uv.Add(ub); B0.uv.Add(uc);
            B0.t.Add(k); B0.t.Add(k + 1); B0.t.Add(k + 2);
        }
        // 사각형 a-b-d-c (a,b 아래 변 / c,d 위 변). 평면 법선 want 쪽이 앞면
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, bool twoSided = false)
        {
            Tri(m, a, b, c, want, ua, ub, uc); Tri(m, b, d, c, want, ub, ud, uc);
            if (twoSided) { Tri(m, a, b, c, -want, ua, ub, uc); Tri(m, b, d, c, -want, ub, ud, uc); }
        }

        // 리본: phis 를 따라 (r(phi,t), y(phi,t)) 띠. 부드러운 정점 법선 + 양면(뒷면은 법선 반대)
        public void Ribbon(Material m, float[] phis, Func<float, float, float> rFn, Func<float, float, float> yFn, int rows, Func<float, float, float, Vector2> uvFn = null, bool twoSided = true, bool shadows = true)
        {
            int N = phis.Length; if (N < 2) return;
            var pos = new Vector3[N, rows + 1]; var uv = new Vector2[N, rows + 1];
            float arc = 0;
            for (int i = 0; i < N; i++)
            {
                float phi = phis[i];
                if (i > 0) arc += Mathf.Abs(phi - phis[i - 1]) * rFn((phi + phis[i - 1]) / 2, 0);
                for (int j = 0; j <= rows; j++)
                {
                    float t = j / (float)rows;
                    pos[i, j] = P(phi, rFn(phi, t), yFn(phi, t));
                    uv[i, j] = uvFn != null ? uvFn(arc, t, phi) : new Vector2(arc, t);
                }
            }
            var nrm = new Vector3[N, rows + 1];
            for (int i = 0; i < N - 1; i++) for (int j = 0; j < rows; j++)
                {
                    var fn = Vector3.Cross(pos[i + 1, j] - pos[i, j], pos[i, j + 1] - pos[i, j]) + Vector3.Cross(pos[i + 1, j + 1] - pos[i + 1, j], pos[i, j + 1] - pos[i + 1, j]);
                    nrm[i, j] += fn; nrm[i + 1, j] += fn; nrm[i, j + 1] += fn; nrm[i + 1, j + 1] += fn;
                }
            var b = B(m, shadows);
            for (int side = 0; side < (twoSided ? 2 : 1); side++)
            {
                int k0 = b.v.Count; float sg = side == 0 ? 1 : -1;
                for (int i = 0; i < N; i++) for (int j = 0; j <= rows; j++)
                    {
                        var nn = nrm[i, j]; nn = nn.sqrMagnitude > 1e-12f ? nn.normalized * sg : Vector3.up;
                        b.v.Add(pos[i, j]); b.n.Add(nn); b.uv.Add(uv[i, j]);
                    }
                for (int i = 0; i < N - 1; i++) for (int j = 0; j < rows; j++)
                    {
                        int a = k0 + i * (rows + 1) + j, c = a + rows + 1;
                        if (side == 0) { b.t.Add(a); b.t.Add(c); b.t.Add(a + 1); b.t.Add(c); b.t.Add(c + 1); b.t.Add(a + 1); }
                        else { b.t.Add(a); b.t.Add(a + 1); b.t.Add(c); b.t.Add(c); b.t.Add(a + 1); b.t.Add(c + 1); }
                    }
            }
        }

        // phi 방향 세로 평면에 세운 (r, y) 다각형 마개 (귀 자르기 삼각분할, 양면)
        public void Cap(Material m, float phi, Vector2[] ry)
        {
            var idx = EarClip(ry);
            var n = Vector3.Cross(P(phi, 1, 0), Vector3.up).normalized; // 면 법선 = 접선 방향
            for (int i = 0; i + 2 < idx.Count; i += 3)
            {
                Vector2 a = ry[idx[i]], b = ry[idx[i + 1]], c = ry[idx[i + 2]];
                var A = P(phi, a.x, a.y); var Bv = P(phi, b.x, b.y); var C = P(phi, c.x, c.y);
                var ua = new Vector2(a.x / 4, a.y / 4); var ub = new Vector2(b.x / 4, b.y / 4); var uc = new Vector2(c.x / 4, c.y / 4);
                Tri(m, A, Bv, C, n, ua, ub, uc); Tri(m, A, Bv, C, -n, ua, ub, uc);
            }
        }
        static List<int> EarClip(Vector2[] p)
        {
            var res = new List<int>(); var V = new List<int>(); for (int i = 0; i < p.Length; i++) V.Add(i);
            float area = 0; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) area += p[j].x * p[i].y - p[i].x * p[j].y;
            bool ccw = area > 0; int guard = 0;
            while (V.Count > 3 && guard++ < 500)
            {
                bool cut = false;
                for (int i = 0; i < V.Count; i++)
                {
                    int i0 = V[(i + V.Count - 1) % V.Count], i1 = V[i], i2 = V[(i + 1) % V.Count];
                    Vector2 a = p[i0], b = p[i1], c = p[i2];
                    float cr = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (ccw ? cr <= 1e-7f : cr >= -1e-7f) continue;
                    bool inside = false;
                    foreach (var k in V) { if (k == i0 || k == i1 || k == i2) continue; if (InTri(p[k], a, b, c)) { inside = true; break; } }
                    if (inside) continue;
                    res.Add(i0); res.Add(i1); res.Add(i2); V.RemoveAt(i); cut = true; break;
                }
                if (!cut) break;
            }
            if (V.Count == 3) { res.Add(V[0]); res.Add(V[1]); res.Add(V[2]); }
            return res;
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }

        // 상자: Unity 좌표 중심·크기·회전. uv 는 면 크기 / tile (m)
        public void Box(Material m, Vector3 c, Vector3 size, Quaternion rot, float tile = 4f, bool shadows = true, float tileV = -1f, bool flatTop = false)
        {
            if (tileV <= 0) tileV = tile;
            B(m, shadows);
            var h = size * 0.5f;
            Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            for (int f = 0; f < 6; f++)
            {
                int a = f / 2; float s = f % 2 == 0 ? 1 : -1;
                var n = ax[a] * s;
                var u = a == 0 ? Vector3.forward : Vector3.right; var v = a == 1 ? Vector3.forward : Vector3.up; // 옆면은 u = 가로, v = 세로
                float hu = Vector3.Dot(Abs(u), h), hv = Vector3.Dot(Abs(v), h), hn = Vector3.Dot(Abs(n), h);
                var o = n * hn;
                Vector3 p0 = o - u * hu - v * hv, p1 = o + u * hu - v * hv, p2 = o - u * hu + v * hv, p3 = o + u * hu + v * hv;
                float su = hu * 2 / tile, sv = hv * 2 / tileV;
                if (flatTop && a == 1) { su = 0.01f; sv = 0.01f; }
                Quad(m, c + rot * p0, c + rot * p1, c + rot * p2, c + rot * p3, rot * n, new Vector2(0, 0), new Vector2(su, 0), new Vector2(0, sv), new Vector2(su, sv));
            }
        }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // 원기둥(위·아래 반지름 다름), 바닥 중심 기준. 뚜껑 포함
        public void Cylinder(Material m, Vector3 bottom, float rBot, float rTop, float h, int seg = 10, bool shadows = true)
        {
            B(m, shadows);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg, am = (a0 + a1) / 2;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)); var dm = new Vector3(Mathf.Cos(am), (rBot - rTop) / Mathf.Max(h, 1e-3f), Mathf.Sin(am));
                Quad(m, bottom + d0 * rBot, bottom + d1 * rBot, bottom + d0 * rTop + Vector3.up * h, bottom + d1 * rTop + Vector3.up * h, dm,
                    new Vector2(i / (float)seg, 0), new Vector2((i + 1f) / seg, 0), new Vector2(i / (float)seg, h / 4), new Vector2((i + 1f) / seg, h / 4));
                Tri(m, bottom + Vector3.up * h, bottom + d0 * rTop + Vector3.up * h, bottom + d1 * rTop + Vector3.up * h, Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero);
                Tri(m, bottom, bottom + d0 * rBot, bottom + d1 * rBot, Vector3.down, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        // 회전체(마운드·불펜 마운드): prof = (반지름, 높이) 바깥 → 가운데. 위로 향하는 면
        public void Lathe(Material m, Vector3 center, Vector2[] prof, int seg, float uvScale = 1f)
        {
            B(m);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                for (int k = 0; k < prof.Length - 1; k++)
                {
                    Vector2 p = prof[k], q = prof[k + 1];
                    Vector3 A = center + new Vector3(Mathf.Cos(a0) * p.x, p.y, Mathf.Sin(a0) * p.x), Bv = center + new Vector3(Mathf.Cos(a1) * p.x, p.y, Mathf.Sin(a1) * p.x);
                    Vector3 C = center + new Vector3(Mathf.Cos(a0) * q.x, q.y, Mathf.Sin(a0) * q.x), D = center + new Vector3(Mathf.Cos(a1) * q.x, q.y, Mathf.Sin(a1) * q.x);
                    Vector2 uA = new Vector2(A.x, A.z) * uvScale, uB = new Vector2(Bv.x, Bv.z) * uvScale, uC = new Vector2(C.x, C.z) * uvScale, uD = new Vector2(D.x, D.z) * uvScale;
                    // 경사면 법선: 바깥쪽 아래로 기운 단면의 수직
                    float dr = q.x - p.x, dy = q.y - p.y, nr, ny;
                    if (dr > 0) { nr = -dy; ny = dr; } else { nr = dy; ny = -dr; } // 단면 접선의 수직 중 위쪽
                    float am = (a0 + a1) / 2; var nm = new Vector3(Mathf.Cos(am) * nr, ny + 1e-4f, Mathf.Sin(am) * nr);
                    if (C.x == D.x && C.z == D.z) Tri(m, A, Bv, C, nm, uA, uB, uC);
                    else Quad(m, A, Bv, C, D, nm, uA, uB, uC, uD);
                }
            }
        }

        // 모은 정점 → 재질별 메시 오브젝트
        public void Flush(Transform parent, string prefix, bool save = true)
        {
            foreach (var m in order)
            {
                var b = bufs[m]; if (b.v.Count == 0) continue;
                var mesh = new Mesh { name = $"{prefix}_{m.name}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetUVs(0, b.uv); mesh.SetTriangles(b.t, 0); mesh.RecalculateBounds();
                try { mesh.RecalculateTangents(); } catch { }
                if (save) { var path = $"Assets/HomerunKing/Generated/{mesh.name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path); }
                var g = new GameObject(mesh.name); g.transform.SetParent(parent, false); g.isStatic = true;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
                mr.shadowCastingMode = b.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            bufs.Clear(); order.Clear();
        }

        public static float[] Arc(float a, float b, int n) { n = Mathf.Max(1, n); var r = new float[n + 1]; for (int i = 0; i <= n; i++) r[i] = a + (b - a) * i / n; return r; }
    }
}
