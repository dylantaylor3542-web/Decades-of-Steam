using UnityEditor;
using UnityEngine;

internal static class LincolnTerrain
{
    const int Samples = 257;
    const float Width = 4828.032f;
    const string Name = "Lincoln 1930 - terrain preview";

    [MenuItem("Decades of Steam/Create Lincoln Terrain")]
    static void Build()
    {
        if (GameObject.Find(Name) != null)
        {
            EditorUtility.DisplayDialog(Name, "This scene already contains the preview.", "OK");
            return;
        }
        var source = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/Lincoln1930.txt");
        if (!source) { Debug.LogError("Missing Lincoln1930.txt in Assets/Editor"); return; }
        var bytes = System.Convert.FromBase64String(source.text);
        if (bytes.Length != Samples * Samples * 2) throw new System.IO.InvalidDataException();
        var heights = new float[Samples, Samples];
        for (int z = 0, k = 0; z < Samples; z++)
            for (int x = 0; x < Samples; x++, k += 2)
                heights[z,x] = (bytes[k] + 256 * bytes[k+1]) / 65536f;
        var data = new TerrainData { heightmapResolution = Samples, size = new Vector3(Width,128,Width) };
        data.SetHeights(0,0,heights);
        AssetDatabase.CreateAsset(data, AssetDatabase.GenerateUniqueAssetPath("Assets/LincolnPreview.asset"));
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = Name;
        go.transform.position = new Vector3(-Width/2,-16,-Width/2);
        go.GetComponent<Terrain>().heightmapPixelError = 1;
        Undo.RegisterCreatedObjectUndo(go, "Create Lincoln terrain");
        Selection.activeGameObject = go;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        AssetDatabase.SaveAssets();
    }
}
