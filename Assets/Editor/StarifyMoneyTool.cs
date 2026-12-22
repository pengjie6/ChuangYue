using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 主题化工具：把游戏里的 3D 钞票模型（money.fbx / money2.fbx）替换为程序化生成的星星网格，
/// 并使用金色发光材质，配合《探索星空之地》的"收集星尘"设定。
/// 全程本地生成，不依赖任何外部资源。
/// </summary>
public static class StarifyMoneyTool
{
    private const string MeshDir = "Assets/Art/Models/Star";
    private const string MeshPath = MeshDir + "/StarMesh.asset";
    private const string MatPath = "Assets/Art/Materials/Star.mat";
    private const string SourceMatPath = "Assets/Art/Materials/Money_Starlight.mat";

    private static readonly string[] PrefabPaths =
    {
        "Assets/Prefabs/Money.prefab",
        "Assets/Prefabs/Money Fall.prefab"
    };

    [MenuItem("Tools/星尘改造/把钞票模型替换成星球碎片")]
    public static void Run()
    {
        EnsureFolder(MeshDir);

        Mesh starMesh = BuildStarMeshAsset();
        Material starMat = BuildStarMaterial();

        int total = 0;
        foreach (string path in PrefabPaths)
        {
            int n = ReplaceInPrefab(path, starMesh, starMat);
            total += n;
            Debug.Log($"[Starify] {path} → 替换 {n} 个钞票网格");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Starify] 完成，共替换 {total} 个模型；星星网格：{MeshPath}；材质：{MatPath}");
    }

    // ---------------------------------------------------------------- 网格生成

    private static Mesh BuildStarMeshAsset()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Star" };
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }

        mesh.Clear();
        mesh.name = "Star";

        const float outerR = 0.30f;    // 外半径：直径约 0.6，和原钞票（0.4 x 0.87）视觉体量相近
        const float innerRatio = 0.46f; // 内半径比例，比例越小星角越尖
        const float thickness = 0.06f;  // 厚度（沿 Y 轴，与原钞票"薄"的方向一致，躺平/竖立姿态不变）
        const int points = 5;

        int n = points * 2;
        float innerR = outerR * innerRatio;
        var contour = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float r = (i % 2 == 0) ? outerR : innerR;
            float ang = Mathf.PI * 0.5f - i * Mathf.PI * 2f / n; // 一个角朝 +Z
            contour[i] = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
        }

        float half = thickness * 0.5f;
        float bulge = thickness * 0.5f; // 中心略微鼓起，形成切面反光，看起来像一颗宝石星

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        Vector3 frontC = new Vector3(0f, half + bulge, 0f);
        Vector3 backC = new Vector3(0f, -half - bulge, 0f);
        Vector3[] frontRing = new Vector3[n];
        Vector3[] backRing = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            frontRing[i] = contour[i] + new Vector3(0f, half, 0f);
            backRing[i] = contour[i] - new Vector3(0f, half, 0f);
        }

        // 正反两面：扇形三角
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            AddTriangle(verts, norms, uvs, tris, frontC, frontRing[i], frontRing[j], Vector3.up, outerR);
            AddTriangle(verts, norms, uvs, tris, backC, backRing[i], backRing[j], Vector3.down, outerR);
        }

        // 侧边：每段轮廓一个四边形（拆两个三角）
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 mid = (frontRing[i] + frontRing[j] + backRing[i] + backRing[j]) * 0.25f;
            Vector3 outward = new Vector3(mid.x, 0f, mid.z).normalized;
            AddTriangle(verts, norms, uvs, tris, frontRing[i], frontRing[j], backRing[j], outward, outerR);
            AddTriangle(verts, norms, uvs, tris, frontRing[i], backRing[j], backRing[i], outward, outerR);
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(false);

        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static void AddTriangle(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs,
        List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float outerR)
    {
        Vector3 nrm = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(nrm, outward) < 0f)
        {
            Vector3 tmp = b;
            b = c;
            c = tmp;
            nrm = -nrm;
        }

        nrm.Normalize();
        int start = verts.Count;
        verts.Add(a);
        verts.Add(b);
        verts.Add(c);
        norms.Add(nrm);
        norms.Add(nrm);
        norms.Add(nrm);
        uvs.Add(PlanarUV(a, outerR));
        uvs.Add(PlanarUV(b, outerR));
        uvs.Add(PlanarUV(c, outerR));
        tris.Add(start);
        tris.Add(start + 1);
        tris.Add(start + 2);
    }

    private static Vector2 PlanarUV(Vector3 v, float outerR)
    {
        float d = outerR * 2f;
        return new Vector2(v.x / d + 0.5f, v.z / d + 0.5f);
    }

    // ---------------------------------------------------------------- 材质生成

    private static Material BuildStarMaterial()
    {
        Material src = AssetDatabase.LoadAssetAtPath<Material>(SourceMatPath);
        if (src == null)
        {
            Debug.LogError($"[Starify] 找不到参照材质 {SourceMatPath}");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            AssetDatabase.CopyAsset(SourceMatPath, MatPath);
            AssetDatabase.Refresh();
            mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        }

        if (mat == null)
        {
            mat = new Material(src);
            AssetDatabase.CreateAsset(mat, MatPath);
        }

        // 金色星体：去掉钞票贴图，改用纯色 + 自发光
        mat.SetTexture("_BaseMap", null);
        mat.SetTexture("_EmissionMap", null);
        mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.35f, 1f));
        mat.SetColor("_Color", new Color(1f, 0.85f, 0.35f, 1f));
        mat.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.22f, 1f));
        mat.SetFloat("_UseEmission", 1f);
        mat.SetFloat("_Smoothness", 0.65f);
        mat.EnableKeyword("_EMISSION");

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ---------------------------------------------------------------- 预制体替换

    private static int ReplaceInPrefab(string path, Mesh starMesh, Material starMat)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        int count = 0;
        try
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                if (m == null || !m.name.ToLowerInvariant().Contains("money"))
                    continue;

                mf.sharedMesh = starMesh;

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && starMat != null)
                {
                    int slots = Mathf.Max(1, mr.sharedMaterials.Length);
                    var mats = new Material[slots];
                    for (int i = 0; i < slots; i++)
                        mats[i] = starMat;
                    mr.sharedMaterials = mats;
                }

                BoxCollider box = mf.GetComponent<BoxCollider>();
                if (box != null)
                {
                    Vector3 size = starMesh.bounds.size;
                    box.size = new Vector3(size.x * 1.02f, Mathf.Max(size.y, 0.12f), size.z * 1.02f);
                    box.center = Vector3.zero;
                }

                count++;
            }

            if (count > 0)
                PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return count;
    }

    // ---------------------------------------------------------------- 工具

    private static void EnsureFolder(string dir)
    {
        if (AssetDatabase.IsValidFolder(dir))
            return;

        string parent = dir.Substring(0, dir.LastIndexOf('/'));
        string leaf = dir.Substring(dir.LastIndexOf('/') + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
