// FieldMask.cs — 그라운드 영역 마스크 굽기 (tools/unity/bake_field.py 의 classify 를 C# 로): R 잔디 · G 흙(내야·마운드) · B 워닝트랙 · A 바깥
//  260m × 260m (x -130~130, z -25~235, 유니티 좌표) 를 2048 + 2x2 슈퍼샘플 → 경계가 부드러움. Field.shader 가 이 위에 실제 크기 텍스처를 깜
using HomerunKing.Sim;
using UnityEditor;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class FieldMask
    {
        const string Path = "Assets/HomerunKing/Generated/field_mask.png";
        static double FenceR(double phi) => S.fenceR(phi);
        static double StandR(double phi)
        {
            double a = System.Math.Abs(phi), FOUL = S.FOUL;
            if (a <= FOUL) return FenceR(phi);
            if (a > 3 * System.Math.PI / 4) return 18 + 4 * (System.Math.PI - a) / (System.Math.PI / 4);
            return System.Math.Max(18, System.Math.Min(100, 22 / System.Math.Sin(System.Math.Max(a - FOUL, 1e-6))));
        }
        static readonly (double, double)[] Bases3 = { (-S.H, S.H), (0.0, 2 * S.H), (S.H, S.H) }, Bases2 = { (-S.H, S.H), (S.H, S.H) };
        // 0 잔디 1 흙 2 마운드(흙) 3 트랙 4 바깥 — x,z 는 sim 좌표
        static int Classify(double x, double z)
        {
            double r = System.Math.Sqrt(x * x + z * z), phi = System.Math.Atan2(x, z), a = System.Math.Abs(phi), FOUL = S.FOUL, H = S.H, BASE = H * System.Math.Sqrt(2);
            bool fair = a <= FOUL;
            bool outside = fair ? r > FenceR(phi) : r > StandR(phi);
            if (outside) return 4;
            bool track = fair ? r > FenceR(phi) - 4.5 : r > StandR(phi) - 2.8;
            if (track) return 3;
            double mx = x, mz = z - 18.44;
            if (System.Math.Sqrt(mx * mx + mz * mz) < 2.74) return 2;
            if (r < 3.96) return 1;
            foreach (var (bx, bz) in Bases3) if (System.Math.Sqrt((x - bx) * (x - bx) + (z - bz) * (z - bz)) < 3.0) return 1;
            foreach (var (bx, bz) in Bases2)
            {
                double t = System.Math.Max(0, System.Math.Min(1, (x * bx + z * bz) / (BASE * BASE)));
                if (System.Math.Sqrt((x - bx * t) * (x - bx * t) + (z - bz * t) * (z - bz * t)) < 0.85) return 1;
            }
            double k = 0.86 * H; bool ig = System.Math.Abs(x) / k + System.Math.Abs(z - H) / k <= 1;
            bool arc = System.Math.Sqrt(mx * mx + mz * mz) < 28.96 && z + 2.55 >= System.Math.Abs(x);
            if (arc && !ig) return 1;
            return 0;
        }
        public static Texture2D Bake(int N = 2048)
        {
            var px = new Color32[N * N]; var w = new float[4]; const float x0 = -130, x1 = 130, z0 = -25, z1 = 235;
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
                {
                    w[0] = w[1] = w[2] = w[3] = 0;
                    for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++)
                        {
                            float ux = x0 + (x1 - x0) * (i + 0.25f + sx * 0.5f) / N, uz = z0 + (z1 - z0) * (j + 0.25f + sy * 0.5f) / N;
                            int c = Classify(-ux, uz); // 유니티 x → sim x
                            w[c == 0 ? 0 : c <= 2 ? 1 : c == 3 ? 2 : 3] += 0.25f;
                        }
                    px[j * N + i] = new Color32((byte)(w[0] * 255), (byte)(w[1] * 255), (byte)(w[2] * 255), (byte)(w[3] * 255));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            System.IO.File.WriteAllBytes(Path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(Path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(Path);
            imp.sRGBTexture = false; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Bilinear; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.maxTextureSize = 4096; imp.alphaIsTransparency = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        }
        // 반복 텍스처: 밉맵 + 이방성 8 + 반복
        public static Texture2D Tiled(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel < 8 || !imp.mipmapEnabled || imp.maxTextureSize < 2048))
            { imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.mipmapEnabled = true; imp.filterMode = FilterMode.Trilinear; imp.maxTextureSize = 2048; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
