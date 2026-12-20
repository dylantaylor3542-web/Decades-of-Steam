using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEngine.SceneManagement;
using System.Globalization;
using System.IO;

internal sealed partial class WithamCountryside
{
    const string FieldsRoot="Canwick parkland and fields";
    static readonly int[] Entrances={698,867,1058,1174};
    static readonly int[] BoundsAt={640,819,982,1088,1200};
    Vector3[] road;
    string fieldFolder;
    Material leaves;

    [MenuItem("Decades of Steam/Canwick Fields")]
    static void Fields()
    {
        var scene=SceneManager.GetActiveScene();
        var ground=GameObject.Find(Ground);
        var t=ground ? ground.GetComponent<Terrain>() : null;
        var col=ground ? ground.GetComponent<TerrainCollider>() : null;
        var native=GameObject.Find(NativeRoot);
        var renderer=native ? native.GetComponentInChildren<MeshRenderer>() : null;
        if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!=ScenePath ||
           SceneManager.sceneCount!=1 || !t || !col || !t.terrainData || t.terrainData!=col.terrainData ||
           !renderer || !renderer.sharedMaterial || !GameObject.Find("Canwick Park road"))
        {
            EditorUtility.DisplayDialog("Canwick","Open the Witham study with native planting and the Canwick road first.","OK");
            return;
        }
        var f=new WithamCountryside{terrain=t,data=t.terrainData,origin=t.transform.position,
            width=t.terrainData.size.x,leaves=renderer.sharedMaterial};
        f.road=System.Array.ConvertAll(File.ReadAllLines("Assets/Editor/CanwickRoute.csv"),row=>{
            var a=System.Array.ConvertAll(row.Split(','),s=>float.Parse(s,CultureInfo.InvariantCulture));
            return new Vector3(a[0],a[1],a[2]);
        });
        if(!GameObject.Find(FieldsRoot))
        {
            if(scene.isDirty || f.data.alphamapLayers!=3 || !AssetDatabase.GetAssetPath(f.data).StartsWith(Folder+"/"))
            {
                EditorUtility.DisplayDialog("Canwick","Save the study scene first. The three original terrain layers are required.","OK");
                return;
            }
            if(!EditorUtility.DisplayDialog("Canwick","Add park trees, hedge boundaries and field entrances? Field colours will use a separate copy of your terrain.","Build","Cancel")) return;
            try { f.BuildFields(col); }
            catch(System.Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Canwick",ex.Message,"OK"); return; }
            finally { EditorUtility.ClearProgressBar(); }
        }
        var view=SceneView.lastActiveSceneView;
        if(view) view.LookAt(f.road[698]+Vector3.up*4,Quaternion.Euler(20,65,0),54,false,true);
    }

    Vector3 Foot(Vector3 p)
    {
        p.y=Height(p.x,p.z);
        return p;
    }

    Vector3 Offset(int i,float metres)
    {
        var direction=road[i+1]-road[i-1];
        return Foot(road[i]+Vector3.Cross(direction,Vector3.up).normalized*metres);
    }

    void Thorn(Vector3 p)
    {
        float h=R(.87f,1.11f)*(.75f+.42f*Noise(p.x*.08f,p.z*.08f));
        Crown(p+Vector3.up*.52f,h,11);
        Crown(p+Vector3.up*(1.13f*h),h*.74f,rng.Next(1,4));
    }

    // Broad, spreading pedunculate oak study.
    void ParkOak(Vector3 p,float h)
    {
        Stem(p-Vector3.up*.45f,p+Vector3.up*h*.62f,h*.034f,0);
        for(int k=0;k<11;k++)
        {
            float a=k*2.4f+R(-.19f,.19f);
            var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var elbow=p+h*(radial*.135f+Vector3.up*(.29f+k*.036f));
            var tip=elbow+h*(radial*(.22f-k*.014f)+Vector3.up*R(.09f,.2f));
            Stem(p+Vector3.up*h*(.23f+k*.026f),elbow,h*.017f,0);
            Stem(elbow,tip,h*.012f,0);
            Crown(tip,h*R(.15f,.225f),1+k%2);
            for(int j=0;j<4;j++)
                Crown(tip+h*new Vector3(R(-.14f,.14f),R(.03f,.15f),R(-.14f,.14f)),h*R(.08f,.13f),rng.Next(1,4));
        }
    }

    void Batch(GameObject root,string label)
    {
        var mesh=new Mesh{indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.SetTriangles(faces,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Save(mesh,fieldFolder+"/"+label+".asset");
        var group=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
        group.transform.SetParent(root.transform,false);
        group.GetComponent<MeshFilter>().sharedMesh=mesh;
        group.GetComponent<MeshRenderer>().sharedMaterial=leaves;
        verts.Clear(); faces.Clear(); uv.Clear();
    }

    void BuildFields(TerrainCollider col)
    {
        EditorUtility.DisplayProgressBar("Canwick","Copying the painted landscape",.1f);
        string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/CanwickFields");
        fieldFolder=Path.GetFileName(path);
        if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(Folder,fieldFolder))) throw new IOException("Cannot create field folder");
        AssetDatabase.SaveAssets();
        string dest=path+"/Fields.asset";
        if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(data),dest)) throw new IOException("Cannot copy landscape");
        var copy=AssetDatabase.LoadAssetAtPath<TerrainData>(dest);
        if(!copy || copy.alphamapLayers!=3 || copy.alphamapTextureCount==0) throw new IOException("Missing paint data");
        foreach(var tex in copy.alphamapTextures)
            if(!tex || AssetDatabase.GetAssetPath(tex)!=dest) throw new IOException("Missing independent terrain textures");
        PaintFields(copy);
        var root=new GameObject(FieldsRoot);
        try
        {
            for(int section=0;section<10;section++)
            {
                EditorUtility.DisplayProgressBar("Canwick","Planting verges and parkland",.25f+section*.055f);
                int start=10+section*120;
                for(int i=start;i<start+120;i++)
                {
                    bool entrance=System.Array.Exists(Entrances,g=>Mathf.Abs(i-g)<5);
                    if(i>=640 && i<=1200 && !entrance) Thorn(Offset(i,6.3f+R(-.2f,.2f)));
                    if(i<990 && i%2==0 && Noise(i*.018f,2)>.48f)
                        Thorn(Offset(i,-7.8f+R(-.4f,.4f)));
                    for(int j=0;j<4;j++)
                    {
                        float d=R(3.9f,5.7f)*(j%2==0?1:-1);
                        if(d>0 && entrance) continue;
                        HairGrass(Foot(Offset(i,d)+Vector3.right*R(-.48f,.48f)),R(.22f,.58f),6);
                    }
                }
                if(start<980)
                    for(int i=start+8;i<Mathf.Min(983,start+120);i+=rng.Next(15,39))
                    {
                        ParkOak(Offset(i,-R(13,31)),R(9,17));
                        if(i>190) ParkOak(Offset(i,-R(48,150)),R(11,20));
                    }
                Batch(root,"Verge "+section);
            }
            foreach(int i in BoundsAt)
            {
                var p=Offset(i,6.3f);
                for(float z=p.z+1;z<-980;z+=1.15f)
                    Thorn(Foot(new Vector3(p.x+R(-.23f,.23f),0,z)));
                Batch(root,"Boundary "+i);
            }
            foreach(int i in Entrances)
            {
                // A pair of gateposts with an open passage.
                var a=Offset(i-3,6.3f); var b=Offset(i+3,6.3f);
                var end=Offset(i-3,11.3f);
                Stem(end+Vector3.up*.15f,end+Vector3.up*1.21f,.082f,0);
                Stem(a+Vector3.up*.23f,end+Vector3.up*1.07f,.055f,0);
                foreach(var post in new[]{a,b}) Stem(post-Vector3.up*.24f,post+Vector3.up*1.46f,.16f,0);
                for(int j=0;j<5;j++)
                {
                    var v=Vector3.up*(.23f+j*.21f);
                    Stem(a+v,end+v,.053f,0);
                }
            }
            Batch(root,"Open gates");
            EditorUtility.SetDirty(copy);
            AssetDatabase.SaveAssets();
        }
        catch { Object.DestroyImmediate(root); throw; }
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.RegisterCreatedObjectUndo(root,FieldsRoot);
        Undo.RecordObjects(new Object[]{terrain,col},FieldsRoot);
        terrain.terrainData=copy; col.terrainData=copy; terrain.Flush();
        Undo.CollapseUndoOperations(group);
        Debug.Log("Canwick fields ready. Save the scene to keep them.");
    }

    void PaintFields(TerrainData copy)
    {
        int n=copy.alphamapResolution;
        float step=width/(n-1);
        int left=Mathf.FloorToInt((1780-origin.x)/step), bottom=Mathf.FloorToInt((-1320-origin.z)/step);
        int w=Mathf.CeilToInt(600/step), h=Mathf.CeilToInt(360/step);
        var paint=copy.GetAlphamaps(left,bottom,w,h);
        int station=640;
        for(int x=0;x<w;x++)
        {
            float east=origin.x+(left+x)*step;
            if(east<road[640].x || east>road[1200].x) continue;
            while(station<1200 && road[station+1].x<east) station++;
            int field=0;
            while(field<3 && east>road[BoundsAt[field+1]].x) field++;
            for(int y=0;y<h;y++)
            {
                float north=origin.z+(bottom+y)*step;
                float depth=north-road[station].z;
                if(depth<6 || north>-980) continue;
                float meadow=(field%2==0 ? .16f : .82f)+.13f*(Noise(east*.03f,north*.03f)-.5f);
                float soil=0;
                foreach(int gate in Entrances)
                    if(Mathf.Abs(east-road[gate].x)<3 && depth<20) soil=.65f;
                paint[y,x,0]=(1-meadow)*(1-soil);
                paint[y,x,1]=meadow*(1-soil);
                paint[y,x,2]=soil;
            }
        }
        copy.SetAlphamaps(left,bottom,paint);
    }
}
