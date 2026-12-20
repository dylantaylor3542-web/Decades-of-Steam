using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

internal sealed class LincolnRoadNetwork
{
    const string Root="Lincoln 1930 road network";
    const int Tile=256, Pad=4, N=Tile+1+2*Pad;
    const float Origin=-2414.016f, Step=4828.032f/4096;
    const string Folder="Assets/WithamStudy";
    struct Segment { public Vector3 a,b; public float radius; }
    readonly Dictionary<int,List<Segment>> tiles=new Dictionary<int,List<Segment>>();
    readonly List<Vector3> vertices=new List<Vector3>();
    readonly List<Vector2> uv=new List<Vector2>();
    readonly List<int> faces=new List<int>();
    readonly Dictionary<long,int> shared=new Dictionary<long,int>();
    readonly float[] distance=new float[N*N], weight=new float[N*N], height=new float[N*N];
    readonly float[] margin=new float[N*N];
    readonly Vector3[] positions=new Vector3[N*N];
    TerrainData source,copy;
    string path;
    GameObject root;
    Material material;

    [MenuItem("Decades of Steam/Lincoln Road Network")]
    static void Open()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount!=1 ||
            scene.path!=Folder+"/WithamStudy.unity")
        {
            EditorUtility.DisplayDialog(Root,"Open the Witham study outside Play mode first.","OK"); return;
        }
        var existing=GameObject.Find(Root);
        if(!existing)
        {
            var t=GameObject.Find("Lincoln 1930 - terrain preview")?.GetComponent<Terrain>();
            var c=t ? t.GetComponent<TerrainCollider>() : null;
            var hill=GameObject.Find("Canwick hill and junction");
            var park=GameObject.Find("Canwick Park road");
            if(scene.isDirty || !hill || !park || !t || !c || !t.terrainData || t.terrainData!=c.terrainData ||
                t.terrainData.heightmapResolution!=4097 || t.terrainData.alphamapLayers!=3 ||
                !AssetDatabase.GetAssetPath(t.terrainData).StartsWith(Folder+"/") ||
                (t.transform.position-new Vector3(Origin,-16,Origin)).sqrMagnitude>.01f ||
                Mathf.Abs(t.terrainData.size.x-4828.032f)>.1f || Mathf.Abs(t.terrainData.size.z-4828.032f)>.1f)
            {
                EditorUtility.DisplayDialog(Root,"Save the Witham study with Canwick Junction built, then try again.","OK"); return;
            }
            if(!EditorUtility.DisplayDialog(Root,"Build the draft roads on a terrain copy? This disables the old Canwick road renderers and colliders. River bridges are still pending. Save the scene after checking the result.","Build","Cancel")) return;
            var builder=new LincolnRoadNetwork{source=t.terrainData};
            try { builder.ReadRoutes(); builder.Build(t,c,park,hill); }
            catch(System.Exception e)
            {
                if(builder.root) Object.DestroyImmediate(builder.root);
                Debug.LogException(e);
                EditorUtility.DisplayDialog(Root,e.Message,"OK");
                return;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }
        Focus(false);
    }

    [MenuItem("Decades of Steam/Road Overview")]
    static void Overview() { Focus(true); }
    [MenuItem("Decades of Steam/Road Views/West Common")]
    static void West() => Visit(-785,6,388);
    [MenuItem("Decades of Steam/Road Views/Newport")]
    static void North() => Visit(652,63,1543);
    [MenuItem("Decades of Steam/Road Views/Boultham")]
    static void South() => Visit(-781,6,-2012);
    [MenuItem("Decades of Steam/Road Views/Eastern streets")]
    static void East() => Visit(1183,7,-189);
    [MenuItem("Decades of Steam/Road Views/City centre")]
    static void City() => Visit(501,17,-34);
    static void Visit(float x,float y,float z)
    {
        var view=SceneView.lastActiveSceneView;
        if(view) view.LookAt(new Vector3(x,y,z),Quaternion.Euler(55,22,0),210,false,true);
    }
    static void Focus(bool all)
    {
        var view=SceneView.lastActiveSceneView;
        if(!view) return;
        if(all) view.LookAt(new Vector3(0,25,0),Quaternion.Euler(90,0,0),2650,true,true);
        else view.LookAt(new Vector3(1100,16,-1511),Quaternion.Euler(49,-62,0),65,false,true);
        view.Repaint();
    }

    static int Bin(float x) => Mathf.Clamp(Mathf.FloorToInt((x-Origin)/(Tile*Step)),0,15);
    void ReadRoutes()
    {
        var bytes=System.Convert.FromBase64String(File.ReadAllText("Assets/Editor/LincolnProfiles.txt"));
        using(var packed=new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress))
        using(var stream=new MemoryStream())
        {
            packed.CopyTo(stream);
            stream.Position=0;
            using(var r=new BinaryReader(stream))
            while(stream.Position<stream.Length)
            {
                float radius=r.ReadUInt16()*.005f;
                int count=r.ReadUInt16(),x=r.ReadInt32(),z=r.ReadInt32(),y=r.ReadInt32();
                var a=new Vector3(x,y,z)*.01f;
                for(int i=1;i<count;i++)
                {
                    x+=r.ReadInt16(); z+=r.ReadInt16(); y+=r.ReadInt16();
                    var b=new Vector3(x,y,z)*.01f;
                    var s=new Segment{a=a,b=b,radius=radius};
                    for(int v=Bin(Mathf.Min(a.z,b.z)-22);v<=Bin(Mathf.Max(a.z,b.z)+22);v++)
                    for(int u=Bin(Mathf.Min(a.x,b.x)-22);u<=Bin(Mathf.Max(a.x,b.x)+22);u++)
                    {
                        int key=v*16+u;
                        if(!tiles.TryGetValue(key,out var list)) tiles[key]=list=new List<Segment>();
                        list.Add(s);
                    }
                    a=b;
                }
            }
        }
        if(tiles.Count==0) throw new IOException("Empty road data.");
    }

    // Evaluate each road in metres on one common grid. Overlapping branches
    // share a single junction surface and a weighted vertical profile.
    void Raster(Segment s,int x0,int z0)
    {
        var d=s.b-s.a;
        float len=d.x*d.x+d.z*d.z;
        if(len<.0001f) return;
        float ax=(s.a.x-Origin)/Step-x0, az=(s.a.z-Origin)/Step-z0;
        int x1=Mathf.Max(0,(int)ax-16), x2=Mathf.Min(N-1,(int)ax+16);
        int z1=Mathf.Max(0,(int)az-16), z2=Mathf.Min(N-1,(int)az+16);
        for(int j=z1;j<=z2;j++) for(int i=x1;i<=x2;i++)
        {
            float x=Origin+(x0+i)*Step-s.a.x,z=Origin+(z0+j)*Step-s.a.z;
            float f=Mathf.Clamp01((x*d.x+z*d.z)/len);
            float u=x-f*d.x,v=z-f*d.z;
            float dist=Mathf.Sqrt(u*u+v*v);
            if(dist>13) continue;
            int k=j*N+i;
            distance[k]=Mathf.Min(distance[k],dist-s.radius);
            float w=1-dist/13;
            w=w*w; w*=w;
            height[k]+=w*(s.a.y+f*d.y-.021f*dist);
            weight[k]+=w;
        }
    }

    void Patch(int key,List<Segment> routes)
    {
        int x0=key%16*Tile,z0=key/16*Tile;
        for(int k=0;k<N*N;k++) { distance[k]=20; weight[k]=height[k]=0; }
        foreach(var s in routes) Raster(s,x0-Pad,z0-Pad);
        var ground=source.GetHeights(x0,z0,Tile+1,Tile+1);
        for(int j=0;j<=Tile;j++) for(int i=0;i<=Tile;i++)
        {
            int k=(j+Pad)*N+i+Pad;
            float d=distance[k];
            margin[k]=d;
            if(d>8 || weight[k]<=0) continue;
            // Round concave corners while keeping straight edges at their traced width.
            if(d>-1 && d<4)
            {
                float sum=0;
                for(int v=-Pad;v<=Pad;v++) for(int u=-Pad;u<=Pad;u++) sum+=distance[k+v*N+u];
                margin[k]=Mathf.Min(d,sum/81);
            }
            float y=height[k]/weight[k];
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.6f,8,margin[k]));
            ground[j,i]=Mathf.Lerp((y+16-.075f)/source.size.y,ground[j,i],t);
            positions[k]=new Vector3(Origin+(x0+i)*Step,y,Origin+(z0+j)*Step);
        }
        copy.SetHeightsDelayLOD(x0,z0,ground);
        vertices.Clear(); uv.Clear(); faces.Clear(); shared.Clear();
        for(int j=Pad;j<Tile+Pad;j++) for(int i=Pad;i<Tile+Pad;i++)
        {
            int k=j*N+i;
            Clip(k,k+N,k+1); Clip(k+1,k+N,k+N+1);
        }
        if(faces.Count==0) return;
        var mesh=new Mesh{indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(faces,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string label="Roads "+(key%16)+"-"+(key/16);
        AssetDatabase.CreateAsset(mesh,path+"/"+label+".asset");
        if(!AssetDatabase.Contains(mesh)) throw new IOException("Failed to save "+label);
        var go=new GameObject(label);
        go.transform.SetParent(root.transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
        go.AddComponent<MeshCollider>().sharedMesh=mesh;
    }

    // Clip triangles at the outside shoulder. Reuse common grid and edge vertices.
    const float Edge=.56f;
    int Point(int a,int b)
    {
        if(a>b) { int tmp=b; b=a; a=tmp; }
        long key=((long)a<<32)|(uint)b;
        if(shared.TryGetValue(key,out int id)) return id;
        float f=a==b ? 0 : Mathf.Clamp01((Edge-margin[a])/(margin[b]-margin[a]));
        var p=Vector3.Lerp(positions[a],positions[b],f);
        float offset=a==b ? margin[a] : Edge;
        p.y-=.105f*Mathf.InverseLerp(-.24f,Edge,offset);
        shared[key]=id=vertices.Count;
        vertices.Add(p); uv.Add(new Vector2(p.x,p.z)/5f);
        return id;
    }
    void Face(int a,int b,int c)
    {
        if(a==b || a==c || b==c) return;
        faces.Add(a); faces.Add(b); faces.Add(c);
    }
    void Clip(int a,int b,int c)
    {
        bool x=margin[a]<Edge,y=margin[b]<Edge,z=margin[c]<Edge;
        if(!x && !y && !z) return;
        if(x && y && z) { Face(Point(a,a),Point(b,b),Point(c,c)); return; }
        if(x==y) { int tmp=a; a=c; c=b; b=tmp; }
        else if(x==z) { int tmp=a; a=b; b=c; c=tmp; }
        int ab=Point(a,b),ac=Point(a,c);
        if(margin[a]<Edge) Face(Point(a,a),ab,ac);
        else { Face(ab,Point(b,b),Point(c,c)); Face(ab,Point(c,c),ac); }
    }

    Material Aggregate()
    {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) throw new IOException("URP Lit unavailable.");
        var tex=new Texture2D(256,256,TextureFormat.RGB24,true){anisoLevel=8};
        var pixels=new Color[256*256];
        var rng=new System.Random(1930);
        for(int i=0;i<pixels.Length;i++)
        {
            float x=(i%256)*Mathf.PI/128,z=(i/256)*Mathf.PI/128;
            float grit=(float)rng.NextDouble()-.5f;
            float shade=.43f+.19f*grit+.014f*Mathf.Sin(5*x+2*Mathf.Sin(z*3))+.012f*Mathf.Cos(8*z-3*x);
            pixels[i]=new Color(shade,shade*.914f,shade*.806f);
        }
        tex.SetPixels(pixels); tex.Apply();
        AssetDatabase.CreateAsset(tex,path+"/Stone.asset");
        var mat=new Material(shader);
        mat.SetTexture("_BaseMap",tex); mat.SetFloat("_Smoothness",.095f);
        AssetDatabase.CreateAsset(mat,path+"/Road.mat");
        if(!AssetDatabase.Contains(mat)||!AssetDatabase.Contains(tex)) throw new IOException("Failed to save road surface");
        return mat;
    }

    void Build(Terrain terrain,TerrainCollider col,GameObject park,GameObject hill)
    {
        EditorUtility.DisplayProgressBar(Root,"Copying the painted terrain",.02f);
        AssetDatabase.SaveAssets();
        path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/RoadNetwork");
        if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(Folder,Path.GetFileName(path))))
            throw new IOException("Cannot create network folder.");
        bool applied=false;
        int group=-1;
        try
        {
            string dest=path+"/Ground.asset";
            if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),dest))
                throw new IOException("Could not copy terrain.");
            copy=AssetDatabase.LoadAssetAtPath<TerrainData>(dest);
            if(!copy || copy.alphamapLayers!=3 || copy.alphamapTextureCount==0)
                throw new IOException("Missing field layers.");
            foreach(var tex in copy.alphamapTextures)
                if(!tex || AssetDatabase.GetAssetPath(tex)!=dest) throw new IOException("Missing independent ground paint.");
            material=Aggregate();
            root=new GameObject(Root);
            int index=0;
            foreach(var tile in tiles)
            {
                if(EditorUtility.DisplayCancelableProgressBar(Root,"Grading road tile "+(++index)+" of "+tiles.Count,.05f+.86f*index/tiles.Count))
                    return;
                Patch(tile.Key,tile.Value);
            }
            EditorUtility.DisplayProgressBar(Root,"Saving road geometry and collision",.94f);
            copy.SyncHeightmap();
            EditorUtility.SetDirty(copy); AssetDatabase.SaveAssets();
            if(root.transform.childCount==0) throw new IOException("Empty network.");
            Undo.IncrementCurrentGroup();
            group=Undo.GetCurrentGroup();
            Undo.RegisterCreatedObjectUndo(root,Root);
            Undo.RecordObjects(new Object[]{terrain,col},Root);
            foreach(var parent in new[]{hill,park})
            {
                foreach(var r in parent.GetComponentsInChildren<MeshRenderer>())
                { Undo.RecordObject(r,Root); r.enabled=false; }
                foreach(var c in parent.GetComponentsInChildren<MeshCollider>())
                { Undo.RecordObject(c,Root); c.enabled=false; }
            }
            terrain.terrainData=copy; col.terrainData=copy;
            terrain.heightmapPixelError=Mathf.Min(terrain.heightmapPixelError,2f);
            terrain.Flush();
            Undo.CollapseUndoOperations(group);
            applied=true;
            Debug.Log("Lincoln roads ready. Check Canwick, then use Road Overview. Save the study to keep the roads.");
        }
        finally
        {
            if(!applied)
            {
                if(group>=0) { Undo.FlushUndoRecordObjects(); Undo.RevertAllDownToGroup(group); }
                if(root) Object.DestroyImmediate(root);
                if(terrain.terrainData!=copy && col.terrainData!=copy) AssetDatabase.DeleteAsset(path);
            }
        }
    }
}
