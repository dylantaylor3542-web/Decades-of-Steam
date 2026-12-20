using System.IO;
using System.IO.Compression;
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
        Apply(null);
    }

    [MenuItem("Decades of Steam/Align Lincoln Terrain")]
    static void Align()
    {
        var go = GameObject.Find(Name);
        var terrain = go ? go.GetComponent<Terrain>() : null;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !terrain || !terrain.terrainData ||
            !go.GetComponent<TerrainCollider>() || go.scene.name != "Lincoln1930" ||
            terrain.terrainData.heightmapResolution != Samples ||
            (terrain.terrainData.size - new Vector3(Width,128,Width)).sqrMagnitude > .01f)
        {
            EditorUtility.DisplayDialog(Name, "Open Lincoln1930 in Edit mode with the original preview terrain.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog(Name, "Apply revised heights to a new terrain copy? This replaces sculpting on the copy. The original asset stays unchanged.", "Apply", "Cancel")) return;
        Apply(terrain);
    }

    [MenuItem("Decades of Steam/Apply Lincoln LiDAR")]
    static void ApplyLidar()
    {
        var go = GameObject.Find(Name);
        var t = go ? go.GetComponent<Terrain>() : null;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !t || !t.terrainData ||
            go.scene.name != "Lincoln1930" || !go.GetComponent<TerrainCollider>() ||
            (go.transform.position-new Vector3(-Width/2,-16,-Width/2)).sqrMagnitude > .01f ||
            (t.terrainData.size-new Vector3(Width,128,Width)).sqrMagnitude > .01f)
        {
            EditorUtility.DisplayDialog(Name, "Open Lincoln1930 in Edit mode with the original terrain transform.", "OK");
            return;
        }
        if (t.terrainData.heightmapResolution != Samples)
        {
            EditorUtility.DisplayDialog(Name, "The terrain already has a different resolution. No change made.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog(Name, "Create a new 4097 × 4097 terrain from modern LiDAR? The current terrain asset stays intact. Manual sculpting will not transfer.", "Apply", "Cancel")) return;
        const int n = 4097;
        try
        {
            EditorUtility.DisplayProgressBar(Name,"Checking LiDAR data",.1f);
            var heights = new float[n,n];
            using (var packed = new MemoryStream(11743646))
            {
                var dir = Path.Combine(Application.dataPath,"..","LincolnLidar");
                for (int i=0; i<8; i++)
                {
                    using (var part = File.OpenRead(Path.Combine(dir,"part0"+i))) part.CopyTo(packed);
                }
                if (packed.Length != 11743646) throw new InvalidDataException("Incomplete LiDAR download.");
                packed.Position=0;
                using (var stream = new GZipStream(packed,CompressionMode.Decompress))
                {
                    var row = new byte[n*2];
                    int value=0;
                    for (int z=0; z<n; z++)
                    {
                        int pos=0;
                        while (pos<row.Length)
                        {
                            int count=stream.Read(row,pos,row.Length-pos);
                            if (count==0) throw new EndOfStreamException();
                            pos+=count;
                        }
                        for (int x=0; x<n; x++)
                        {
                            value+=unchecked((short)(row[2*x] | (row[2*x+1]<<8)));
                            if (value<0 || value>12800) throw new InvalidDataException("Invalid elevation.");
                            heights[z,x]=value/12800f;
                        }
                    }
                    if (stream.ReadByte()!=-1) throw new InvalidDataException("Unexpected samples.");
                }
            }
            EditorUtility.DisplayProgressBar(Name,"Building terrain and collider",.6f);
            var data = Object.Instantiate(t.terrainData);
            data.heightmapResolution=n;
            data.size=new Vector3(Width,128,Width);
            data.SetHeights(0,0,heights);
            ReplaceTerrain(t,data,"Assets/LincolnLiDAR.asset");
            Debug.Log("Lincoln LiDAR applied. 4097 samples per side, 1.179 m spacing. Save the scene.");
        }
        catch (System.Exception error)
        {
            Debug.LogException(error);
            EditorUtility.DisplayDialog(Name,error.Message,"OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Apply(Terrain existing)
    {
        var source = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/Lincoln1930.txt");
        if (!source) { Debug.LogError("Missing Lincoln1930.txt in Assets/Editor"); return; }
        var bytes = System.Convert.FromBase64String(source.text);
        if (bytes.Length != Samples * Samples * 2) throw new System.IO.InvalidDataException();
        var heights = new float[Samples, Samples];
        for (int z = 0, k = 0; z < Samples; z++)
            for (int x = 0; x < Samples; x++, k += 2)
                heights[z,x] = (bytes[k] + 256 * bytes[k+1]) / 65536f;
        var data = existing ? Object.Instantiate(existing.terrainData) : new TerrainData { heightmapResolution = Samples, size = new Vector3(Width,128,Width) };
        data.SetHeights(0,0,heights);
        if (existing)
        {
            ReplaceTerrain(existing,data,"Assets/LincolnAligned.asset");
            return;
        }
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

    static void ReplaceTerrain(Terrain existing, TerrainData data, string path)
    {
        var collider = existing.GetComponent<TerrainCollider>();
        AssetDatabase.CreateAsset(data, AssetDatabase.GenerateUniqueAssetPath(path));
        Undo.RecordObjects(new Object[] { existing, collider }, "Align Lincoln terrain");
        existing.terrainData = data;
        collider.terrainData = data;
        existing.Flush();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
        AssetDatabase.SaveAssets();
        LincolnOverlay.ResetForTerrain(existing);
    }
}
