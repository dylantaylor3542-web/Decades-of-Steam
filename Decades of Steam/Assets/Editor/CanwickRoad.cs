using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using System.IO;
using System.Globalization;

internal static class CanwickRoad
{
    const string Root = "Canwick Park road";
    const string Study = "Assets/WithamStudy/";
    const string Route = "Assets/Editor/CanwickRoute.csv";

    [MenuItem("Decades of Steam/Canwick Park Road")]
    static void Open()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 ||
            scene.path != Study+"WithamStudy.unity")
        {
            EditorUtility.DisplayDialog(Root,"Exit Play mode and open Witham Countryside first.","OK");
            return;
        }
        var line = System.Array.ConvertAll(File.ReadAllLines(Route), row => {
            var f = System.Array.ConvertAll(row.Split(','), n => float.Parse(n,CultureInfo.InvariantCulture));
            return new Vector3(f[0],f[1],f[2]);
        });
        if (!GameObject.Find(Root))
        {
            var go = GameObject.Find("Lincoln 1930 - terrain preview");
            var t = go ? go.GetComponent<Terrain>() : null;
            var c = go ? go.GetComponent<TerrainCollider>() : null;
            if (!t || !c || !t.terrainData || c.terrainData != t.terrainData ||
                t.terrainData.heightmapResolution != 4097 ||
                Vector3.Distance(t.transform.position,new Vector3(-2414.016f,-16,-2414.016f)) > .1f ||
                Mathf.Abs(t.terrainData.size.x-4828.032f)>.1f || Mathf.Abs(t.terrainData.size.z-4828.032f)>.1f)
            {
                EditorUtility.DisplayDialog(Root,"Expected the original Witham study terrain and matching collider.","OK");
                return;
            }
            if (!EditorUtility.DisplayDialog(Root,"Add a 1.21 km road and grade a copy of the study terrain? Save the scene to keep it.","Build","Cancel")) return;
            try
            {
                EditorUtility.DisplayProgressBar(Root,"Grading verges and laying the surface",.45f);
                Build(t,c,line);
            }
            finally { EditorUtility.ClearProgressBar(); }
        }
        var view = SceneView.lastActiveSceneView;
        if (view)
        {
            var heading = line[190]-line[150];
            view.LookAt(line[190]+Vector3.up*2, Quaternion.Euler(9,Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg,0),19,false,true);
            view.Repaint();
        }
    }

    // Route stations are one metre apart. Project nearby height samples onto
    // the nearest segment so the road can turn without stretching its width.
    static void Grade(TerrainData data,Vector3 origin,Vector3[] line,int split=-1)
    {
        float step = data.heightmapScale.x;
        int x0 = Mathf.FloorToInt(((split<0?1180:780)-origin.x)/step), z0 = Mathf.FloorToInt(((split<0?-1500:-1920)-origin.z)/step);
        int w = Mathf.CeilToInt((split<0?1200:560)/step), h = Mathf.CeilToInt((split<0?320:1100)/step);
        var heights = data.GetHeights(x0,z0,w,h);
        var distances = new float[h,w];
        var target = new float[h,w];
        for (int i=1;i<line.Length;i++)
        {
            if(i==split) continue;
            var a = line[i-1];
            var dir = line[i]-a;
            float u = (a.x-origin.x)/step-x0, v = (a.z-origin.z)/step-z0;
            for(int j=(int)v-11;j<=(int)v+11;j++)
            for(int k=(int)u-11;k<=(int)u+11;k++)
            {
                if(j<0 || k<0 || j>=h || k>=w) continue;
                float x=(k-u)*step, z=(j-v)*step;
                float f=Mathf.Clamp01((dir.x*x+dir.z*z)/(dir.x*dir.x+dir.z*dir.z));
                x-=f*dir.x; z-=f*dir.z;
                float d=Mathf.Sqrt(x*x+z*z);
                if(d>=10 || (distances[j,k]>0 && d+1>=distances[j,k])) continue;
                distances[j,k]=d+1;
                float cut=split<0 ? 0 : .14f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,19,Vector3.Distance(a,line[Turn]))));
                target[j,k]=(a.y+f*dir.y-cut-.04f-.022f*d-origin.y)/data.size.y;
            }
        }
        for(int j=0;j<h;j++) for(int k=0;k<w;k++)
        {
            if(distances[j,k]==0) continue;
            float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,10,distances[j,k]-1));
            heights[j,k]=Mathf.Lerp(target[j,k],heights[j,k],mix);
        }
        data.SetHeights(x0,z0,heights);
    }

    static Texture2D Surface()
    {
        const int n=512;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){anisoLevel=8};
        var pixels=new Color32[n*n];
        var rng=new System.Random(1930);
        for(int j=0;j<n;j++) for(int i=0;i<n;i++)
        {
            float x=(i+.5f)/n, a=j*2*Mathf.PI/n;
            float grain=(float)rng.NextDouble()-.5f;
            float d=Mathf.Abs(x-.5f)*9;
            float mottling=Mathf.PerlinNoise(18*x+2*Mathf.Cos(a),2*Mathf.Sin(a)+12)-.5f;
            float verge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.55f,3.1f,d+.36f*mottling+.15f*grain));
            var colour=Color.Lerp(new Color(.42f,.395f,.355f),new Color(.49f,.40f,.29f),verge);
            float track=Mathf.Exp(-12*Mathf.Pow(Mathf.Abs(d-1.36f)-.77f,2));
            colour*=1+.29f*grain+.19f*mottling-.08f*track;
            colour.a=1;
            pixels[j*n+i]=colour;
        }
        tex.SetPixels32(pixels); tex.Apply();
        return tex;
    }

    // Copy the serialized asset including Unity's embedded splat textures.
    // Instantiating just the TerrainData can leave those references unsaved.
    static TerrainData CopyPaintedTerrain(TerrainData source,string destination)
    {
        if (!source || source.alphamapLayers < 3)
            throw new IOException("Witham study terrain layers are missing.");
        AssetDatabase.SaveAssets();
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),destination))
            throw new IOException("Unable to copy the painted terrain.");
        var copy=AssetDatabase.LoadAssetAtPath<TerrainData>(destination);
        if (!copy || copy.alphamapLayers!=source.alphamapLayers ||
            copy.alphamapResolution!=source.alphamapResolution || copy.alphamapTextureCount==0)
            throw new IOException("The copied terrain is missing its paint data.");
        foreach (var texture in copy.alphamapTextures)
            if (!texture || AssetDatabase.GetAssetPath(texture)!=destination)
                throw new IOException("Terrain paint texture is missing or shared.");
        // The original study blends pasture and meadow across the entire map.
        var sample=copy.GetAlphamaps(copy.alphamapWidth/2,copy.alphamapHeight/2,64,64);
        for(int y=0;y<64;y++) for(int x=0;x<64;x++)
            if(sample[y,x,1]>.01f) return copy;
        throw new IOException("The source meadow paint appears empty. The scene was left unchanged.");
    }

    [MenuItem("Decades of Steam/Repair Canwick Ground")]
    static void Repair()
    {
        var scene=SceneManager.GetActiveScene();
        var ground=GameObject.Find("Lincoln 1930 - terrain preview");
        var t=ground ? ground.GetComponent<Terrain>() : null;
        var c=ground ? ground.GetComponent<TerrainCollider>() : null;
        const string original=Study+"StudyTerrain.asset";
        var source=AssetDatabase.LoadAssetAtPath<TerrainData>(original);
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount!=1 ||
           scene.path!=Study+"WithamStudy.unity" || !GameObject.Find(Root) ||
           !t || !c || !source || !t.terrainData || t.terrainData!=c.terrainData ||
           t.terrainData==source || t.terrainData.size!=source.size ||
           t.terrainData.heightmapResolution!=source.heightmapResolution)
        {
            EditorUtility.DisplayDialog(Root,"Open WithamStudy with the built road and matching terrain collider first.","OK");
            return;
        }
        if(!EditorUtility.DisplayDialog(Root,"Restore the original Witham grass, meadow and silt on a new terrain copy? This keeps the current heights and leaves the old asset intact. Custom painting on the road copy will not carry over.","Repair","Cancel")) return;
        try
        {
            var current=t.terrainData;
            string path=AssetDatabase.GenerateUniqueAssetPath(Study+"CanwickRestored.asset");
            EditorUtility.DisplayProgressBar(Root,"Copying the original ground textures",.1f);
            var restored=CopyPaintedTerrain(source,path);
            int n=current.heightmapResolution;
            for(int y=0;y<n;y+=256)
            {
                EditorUtility.DisplayProgressBar(Root,"Keeping road and bank heights",.2f+.7f*y/n);
                restored.SetHeightsDelayLOD(0,y,current.GetHeights(0,y,n,Mathf.Min(256,n-y)));
            }
            restored.SyncHeightmap();
            EditorUtility.SetDirty(restored);
            AssetDatabase.SaveAssets();
            Undo.RecordObjects(new Object[]{t,c},"Restore Canwick ground");
            t.terrainData=restored;
            c.terrainData=restored;
            t.Flush();
            SceneView.RepaintAll();
            Debug.Log("Canwick ground restored. Save the scene to keep it.");
        }
        catch(System.Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog(Root,ex.Message,"OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Build(Terrain t,TerrainCollider collider,Vector3[] line)
    {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) throw new IOException("URP Lit is missing");

        var mesh=Ribbon(line);
        var texture=Surface();
        var mat=new Material(shader);
        mat.SetTexture("_BaseMap",texture);
        mat.SetFloat("_Smoothness",.11f);
        string folder=AssetDatabase.GenerateUniqueAssetPath(Study+"Canwick");
        if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/WithamStudy",Path.GetFileName(folder))))
            throw new IOException("Cannot create road folder");
        var data=CopyPaintedTerrain(t.terrainData,folder+"/GradedTerrain.asset");
        Grade(data,t.transform.position,line);
        EditorUtility.SetDirty(data);
        AssetDatabase.CreateAsset(texture,folder+"/Aggregate.asset");
        AssetDatabase.CreateAsset(mat,folder+"/Road.mat");
        AssetDatabase.CreateAsset(mesh,folder+"/Road.asset");
        AssetDatabase.SaveAssets();
        if(!AssetDatabase.Contains(data)||!AssetDatabase.Contains(mesh)||!AssetDatabase.Contains(mat)||!AssetDatabase.Contains(texture))
            throw new IOException("Road assets could not be saved");
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.RecordObjects(new Object[]{t,collider},Root);
        t.terrainData=data; collider.terrainData=data; t.Flush();
        var road=new GameObject(Root);
        road.AddComponent<MeshFilter>().sharedMesh=mesh;
        road.AddComponent<MeshRenderer>().sharedMaterial=mat;
        road.AddComponent<MeshCollider>().sharedMesh=mesh;
        Undo.RegisterCreatedObjectUndo(road,Root);
        Undo.CollapseUndoOperations(group);
    }

    const int Turn=716, Split=1134;
    const string Hill="Canwick hill and junction";

    static Mesh Ribbon(Vector3[] line,bool main=false,Vector3[] trunk=null,Vector3[] existing=null)
    {
        float[] offsets={-4.5f,-3.35f,-2.75f,-1.4f,0,1.4f,2.75f,3.35f,4.5f};
        int w=offsets.Length;
        var verts=new Vector3[line.Length*w];
        var uv=new Vector2[verts.Length];
        var indices=new int[6*(w-1)*(line.Length-1)];
        int next=0;
        for(int i=0;i<line.Length;i++)
        {
            var forward=line[Mathf.Min(i+1,line.Length-1)]-line[Mathf.Max(0,i-1)];
            var side=Vector3.Cross(forward,Vector3.up).normalized;
            for(int j=0;j<w;j++)
            {
                int k=i*w+j;
                float d=Mathf.Abs(offsets[j]);
                var point=line[i]+side*offsets[j];
                point.y-=.022f*d+Mathf.Max(0,d-2.75f)*.035f;
                if(j==0 || j==w-1) point.y-=.32f;
                if(trunk!=null)
                {
                    // Stitch nine points across the mouth to eight main-road segments.
                    if(i<14)
                    {
                        var end=line[14]+Vector3.Cross(line[15]-line[13],Vector3.up).normalized*offsets[j];
                        end.y+=point.y-line[i].y;
                        point=Vector3.Lerp(trunk[(Turn+4-j)*w+6],end,i/14f);
                    }
                    if(i==line.Length-1) point=existing[j];
                }
                verts[k]=point;
                uv[k]=new Vector2(.5f+offsets[j]/9,i/9f);
                if(i==0 || j==0) continue;
                if(main && i>Turn-4 && i<=Turn+4 && j>6) continue;
                indices[next++]=k-w-1; indices[next++]=k-w; indices[next++]=k;
                indices[next++]=k-w-1; indices[next++]=k; indices[next++]=k-1;
            }
        }
        System.Array.Resize(ref indices,next);
        var mesh=new Mesh {vertices=verts,uv=uv,triangles=indices};
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    [MenuItem("Decades of Steam/Canwick Junction")]
    static void Junction()
    {
        var scene=SceneManager.GetActiveScene();
        var t=GameObject.Find("Lincoln 1930 - terrain preview")?.GetComponent<Terrain>();
        var col=t ? t.GetComponent<TerrainCollider>() : null;
        var park=GameObject.Find(Root);
        if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!=Study+"WithamStudy.unity" ||
           SceneManager.sceneCount!=1 || !park || !t || !col || !t.terrainData ||
           col.terrainData!=t.terrainData || !GameObject.Find("Canwick parkland and fields"))
        {
            EditorUtility.DisplayDialog(Hill,"Open the Witham study with the road and fields first.","OK");
            return;
        }
        var points=System.Array.ConvertAll(File.ReadAllLines("Assets/Editor/CanwickHill.csv"),row=>{
            var a=System.Array.ConvertAll(row.Split(','),v=>float.Parse(v,CultureInfo.InvariantCulture));
            return new Vector3(a[0],a[1],a[2]);
        });
        if(!GameObject.Find(Hill))
        {
            if(scene.isDirty) { EditorUtility.DisplayDialog(Hill,"Save the scene first.","OK"); return; }
            if(!EditorUtility.DisplayDialog(Hill,"Extend the road to a junction and add the hill route on a copy of the terrain?","Build","Cancel")) return;
            try
            {
                EditorUtility.DisplayProgressBar(Hill,"Grading the hill and joining the roads",.4f);
                var path=AssetDatabase.GenerateUniqueAssetPath(Study+"CanwickHill");
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/WithamStudy",Path.GetFileName(path))))
                    throw new IOException("Unable to create hill folder");
                var data=CopyPaintedTerrain(t.terrainData,path+"/Hill.asset");
                Grade(data,t.transform.position,points,Split);
                EditorUtility.SetDirty(data);
                var main=Ribbon(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(points,Split)),true);
                var link=Ribbon(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(points,Split)),
                    false,main.vertices,park.GetComponent<MeshFilter>().sharedMesh.vertices);
                AssetDatabase.CreateAsset(main,path+"/Main.asset");
                AssetDatabase.CreateAsset(link,path+"/Link.asset");
                AssetDatabase.SaveAssets();
                if(!AssetDatabase.Contains(main)||!AssetDatabase.Contains(link)) throw new IOException("Could not save road meshes");
                var root=new GameObject(Hill);
                foreach(var mesh in new[]{main,link})
                {
                    var obj=new GameObject(mesh==main?"Hill road":"Park approach");
                    obj.transform.SetParent(root.transform,false);
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial=park.GetComponent<MeshRenderer>().sharedMaterial;
                    obj.AddComponent<MeshCollider>().sharedMesh=mesh;
                }
                Undo.IncrementCurrentGroup();
                int group=Undo.GetCurrentGroup();
                Undo.RegisterCreatedObjectUndo(root,Hill);
                Undo.RecordObjects(new Object[]{t,col},Hill);
                t.terrainData=data; col.terrainData=data; t.Flush();
                Undo.CollapseUndoOperations(group);
                Debug.Log("Canwick junction ready. Save the scene to keep it.");
            }
            catch(System.Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog(Hill,e.Message,"OK"); return; }
            finally { EditorUtility.ClearProgressBar(); }
        }
        var view=SceneView.lastActiveSceneView;
        if(view) view.LookAt(points[Turn],Quaternion.Euler(40,-65,0),62,false,true);
    }
}
