using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class LincolnOverlay : EditorWindow
{
    const string Folder = "Assets/Editor/";
    Terrain terrain;
    Mesh mesh;
    Material ink;
    Texture2D map;
    [SerializeField] bool visible = true;
    [SerializeField] float opacity = .85f, east, north, angle;
    [MenuItem("Decades of Steam/Historical Map")]
    static void Open() => GetWindow<LincolnOverlay>("Lincoln map").Show();

    internal static void ResetForTerrain(Terrain target)
    {
        var window = GetWindow<LincolnOverlay>("Lincoln map");
        window.terrain = target;
        window.east = window.north = window.angle = 0;
        window.visible = true;
        window.Build();
        window.Show();
    }

    void OnEnable() { SceneView.duringSceneGui += Draw; }
    void OnDisable()
    {
        SceneView.duringSceneGui -= Draw;
        Clear();
        SceneView.RepaintAll();
    }
    void Clear()
    {
        if (mesh) DestroyImmediate(mesh);
        if (ink) DestroyImmediate(ink);
        if (map) DestroyImmediate(map);
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Lincoln | OS 1932 edition", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Approximate alignment for 1930 planning. Scene view only. Close this panel to hide.",MessageType.Info);
        if (!terrain || !mesh)
        {
            var go = GameObject.Find("Lincoln 1930 - terrain preview");
            terrain = go ? go.GetComponent<Terrain>() : null;
            if (!terrain || !terrain.terrainData)
            {
                EditorGUILayout.HelpBox("Open the Lincoln1930 scene.", MessageType.Warning);
                return;
            }
            Build();
        }
        if (!ink || !map || !mesh) { EditorGUILayout.LabelField("Check map and shader in Assets/Editor."); return; }
        EditorGUI.BeginChangeCheck();
        visible = EditorGUILayout.Toggle("Show map", visible);
        opacity = EditorGUILayout.Slider("Opacity",opacity,0,1);
        east = EditorGUILayout.FloatField("East (m)",east);
        north = EditorGUILayout.FloatField("North (m)",north);
        angle = EditorGUILayout.Slider("Clockwise (degrees)",angle,-5,5);
        if (GUILayout.Button("Reset alignment")) { east = north = angle = 0; GUI.changed = true; }
        if (GUILayout.Button("Refresh terrain")) { Build(); GUI.changed = true; }
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
    }

    void Build()
    {
        Clear();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder+"LincolnOverlay.shader");
        string file = Folder+"LincolnMap.jpg";
        if (!shader || !System.IO.File.Exists(file)) return;
        map = new Texture2D(2,2,TextureFormat.RGBA32,true) { hideFlags = HideFlags.HideAndDontSave };
        if (!map.LoadImage(System.IO.File.ReadAllBytes(file),true)) { Clear(); return; }
        map.wrapMode = TextureWrapMode.Clamp;
        ink = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        ink.SetTexture("_Map",map);
        var d = terrain.terrainData;
        // Keep the editor-only drawing mesh small even with 4097 terrain samples.
        int n = Mathf.Min(513,d.heightmapResolution);
        float[,] h = d.GetInterpolatedHeights(0,0,n,n,1f/(n-1),1f/(n-1));
        var v = new Vector3[n*n];
        var uv = new Vector2[v.Length];
        var indices = new int[6*(n-1)*(n-1)];
        int k = 0;
        for (int z=0; z<n; z++)
        for (int x=0; x<n; x++)
        {
            int i = z*n+x;
            uv[i] = new Vector2(x,z)/(n-1);
            v[i] = new Vector3(uv[i].x*d.size.x,h[z,x]+.4f,uv[i].y*d.size.z);
            if (x==n-1 || z==n-1) continue;
            indices[k++]=i; indices[k++]=i+n; indices[k++]=i+1;
            indices[k++]=i+1; indices[k++]=i+n; indices[k++]=i+n+1;
        }
        mesh = new Mesh { hideFlags=HideFlags.HideAndDontSave, indexFormat=IndexFormat.UInt32 };
        mesh.vertices=v; mesh.uv=uv; mesh.triangles=indices;
        SceneView.RepaintAll();
    }
    void Draw(SceneView view)
    {
        if (!visible || !terrain || !mesh || !ink || Event.current.type!=EventType.Repaint) return;
        var size = terrain.terrainData.size;
        // At map scale Unity simplifies the terrain independently of our reference mesh.
        // In plan view draw over it, but preserve occlusion when inspecting slopes.
        bool topDown = Vector3.Dot(view.camera.transform.forward, Vector3.down) > 0.999f;
        ink.SetInt("_DepthTest", (int)(topDown ? CompareFunction.Always : CompareFunction.LessEqual));
        ink.SetVector("_Align",new Vector4(east/size.x,north/size.z,angle*Mathf.Deg2Rad,opacity));
        if (ink.SetPass(0)) Graphics.DrawMeshNow(mesh,terrain.transform.localToWorldMatrix);
    }
}
