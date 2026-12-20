using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class WithamPreview
{
    const string Label = "River Witham - east reach";
    const float Level = 3.13f;

    [MenuItem("Decades of Steam/Preview River Witham")]
    static void ShowReach()
    {
        var go = GameObject.Find("Lincoln 1930 - terrain preview");
        var terrain = go ? go.GetComponent<Terrain>() : null;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !terrain || !terrain.terrainData ||
            go.scene.name != "Lincoln1930" || terrain.terrainData.heightmapResolution != 4097 ||
            (go.transform.position-new Vector3(-2414.016f,-16,-2414.016f)).sqrMagnitude > .01f ||
            (terrain.terrainData.size-new Vector3(4828.032f,128,4828.032f)).sqrMagnitude > .01f)
        {
            EditorUtility.DisplayDialog(Label,"Open Lincoln1930 with the LiDAR terrain in Edit mode.","OK");
            return;
        }

        var river = GameObject.Find(Label);
        if (!river)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/WithamWater.shader");
            if (!shader || !shader.isSupported)
            {
                EditorUtility.DisplayDialog(Label,"Water shader unavailable. Check the Console.","OK");
                return;
            }
            var rows = File.ReadAllLines(Path.Combine(Application.dataPath,"Editor","WithamBanks.csv"));
            var mesh = MakeMesh(rows);
            var water = new Material(shader) { name = "Witham water" };
            AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath("Assets/WithamReach.asset"));
            AssetDatabase.CreateAsset(water,AssetDatabase.GenerateUniqueAssetPath("Assets/WithamWater.mat"));
            river = new GameObject(Label,typeof(MeshFilter),typeof(MeshRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(river,go.scene);
            river.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = river.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Undo.RegisterCreatedObjectUndo(river,"Add Witham preview");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
            AssetDatabase.SaveAssets();
        }
        foreach (var panel in Resources.FindObjectsOfTypeAll<LincolnOverlay>()) panel.Close();
        Selection.activeGameObject = null;
        var view = SceneView.lastActiveSceneView;
        if (view)
        {
            view.LookAt(new Vector3(1660,Level,-467), Quaternion.Euler(19,78,0), 55f,false,true);
            view.Repaint();
        }
        Debug.Log("Witham preview ready. Reuse the menu to return to the bend. Save the scene to keep it.");
    }

    static Mesh MakeMesh(string[] rows)
    {
        var vertices = new Vector3[rows.Length*2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[(rows.Length-1)*6];
        for (int i=0;i<rows.Length;i++)
        {
            string[] fields = rows[i].Split(',');
            float x = float.Parse(fields[0],CultureInfo.InvariantCulture);
            float north = float.Parse(fields[1],CultureInfo.InvariantCulture);
            float south = float.Parse(fields[2],CultureInfo.InvariantCulture);
            int k = 2*i;
            vertices[k] = new Vector3(x,Level,north);
            vertices[k+1] = new Vector3(x,Level,south);
            uv[k] = new Vector2(0,north-south);
            uv[k+1] = new Vector2(1,north-south);
            if(i==0) continue;
            int t=6*(i-1);
            triangles[t]=k-2; triangles[t+1]=k; triangles[t+2]=k-1;
            triangles[t+3]=k-1; triangles[t+4]=k; triangles[t+5]=k+1;
        }
        var mesh = new Mesh { name = Label, vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
