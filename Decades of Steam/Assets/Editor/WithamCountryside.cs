using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal sealed class WithamCountryside
{
    const string Folder = "Assets/WithamStudy";
    const string ScenePath = Folder + "/WithamStudy.unity";
    const string Ground = "Lincoln 1930 - terrain preview";
    const string River = "River Witham - east reach";
    const float Water = 3.13f;
    Terrain terrain;
    TerrainData data;
    Vector3[] banks;
    Vector3 origin;
    float width;
    readonly System.Random rng = new System.Random(1930);
    float R(float a,float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
    static float Noise(float x,float z) => Mathf.PerlinNoise(x+123.4f,z+456.1f);

    [MenuItem("Decades of Steam/Witham Countryside")]
    static void Open()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene=SceneManager.GetActiveScene();
        if(SceneManager.sceneCount!=1 || scene.isDirty)
        {
            EditorUtility.DisplayDialog("Witham","Save your scene and keep just one scene open, then try again.","OK");
            return;
        }
        if(scene.path!=ScenePath)
        {
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                EditorSceneManager.OpenScene(ScenePath);
            else
            {
                var ground=GameObject.Find(Ground);
                var t=ground ? ground.GetComponent<Terrain>() : null;
                var river=GameObject.Find(River);
                if(scene.name!="Lincoln1930" || !t || !t.terrainData || t.terrainData.heightmapResolution!=4097 ||
                   !river || !river.GetComponent<MeshFilter>() || !river.GetComponent<MeshFilter>().sharedMesh)
                {
                    EditorUtility.DisplayDialog("Witham","Open the saved Lincoln1930 scene with LiDAR and the east reach.","OK");
                    return;
                }
                if(AssetDatabase.IsValidFolder(Folder))
                {
                    EditorUtility.DisplayDialog("Witham","WithamStudy already exists without its scene. Rename that folder before retrying.","OK");
                    return;
                }
                if(!EditorUtility.DisplayDialog("Witham","Build and open a separate landscape study? This copies the terrain and leaves Lincoln1930 untouched.","Build","Cancel")) return;
                var path=scene.path;
                try
                {
                    EditorUtility.DisplayProgressBar("Witham","Copying terrain",.1f);
                    AssetDatabase.CreateFolder("Assets","WithamStudy");
                    // Use a temporary copy until the whole scene has been built.
                    string temp=Folder+"/Working.unity";
                    if(!EditorSceneManager.SaveScene(scene,temp,true)) throw new IOException("Scene copy failed");
                    var copy=EditorSceneManager.OpenScene(temp);
                    new WithamCountryside().Build();
                    AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(copy,ScenePath)) throw new IOException("Scene save failed");
                    AssetDatabase.DeleteAsset(temp);
                }
                catch(System.Exception ex)
                {
                    Debug.LogException(ex);
                    if(SceneManager.GetActiveScene().path!=path) EditorSceneManager.OpenScene(path);
                    EditorUtility.DisplayDialog("Witham",ex.Message,"OK");
                    return;
                }
                finally { EditorUtility.ClearProgressBar(); }
            }
        }
        foreach(var window in Resources.FindObjectsOfTypeAll<LincolnOverlay>()) window.Close();
        Selection.activeGameObject=null;
        var view=SceneView.lastActiveSceneView;
        if(view) { view.sceneLighting=true; view.LookAt(new Vector3(1660,4,-467),Quaternion.Euler(10,76,0),28f,false,true); view.Repaint(); }
    }

    static T Save<T>(T asset,string file) where T : Object
    {
        AssetDatabase.CreateAsset(asset,Folder+"/"+file);
        if(!AssetDatabase.Contains(asset)) throw new IOException("Unable to save "+file);
        return asset;
    }
    float Bank(float x,int side)
    {
        float u=Mathf.Clamp((x-banks[0].x)/(banks[2].x-banks[0].x),0,banks.Length/2-1.001f);
        int i=(int)u;
        return Mathf.Lerp(banks[i*2+side].z,banks[i*2+side+2].z,u-i);
    }
    float Height(float x,float z) => origin.y+data.GetInterpolatedHeight((x-origin.x)/width,(z-origin.z)/width);
    void Build()
    {
        terrain=GameObject.Find(Ground).GetComponent<Terrain>();
        origin=terrain.transform.position;
        var river=GameObject.Find(River);
        banks=river.GetComponent<MeshFilter>().sharedMesh.vertices;
        data=Save(Object.Instantiate(terrain.terrainData),"StudyTerrain.asset");
        width=data.size.x;
        terrain.terrainData=data;
        terrain.GetComponent<TerrainCollider>().terrainData=data;
        Soften();
        EditorUtility.DisplayProgressBar("Witham","Painting grass and shoreline",.35f);
        Paint();
        terrain.Flush();
        var sun=GameObject.Find("Directional Light").GetComponent<Light>();
        sun.transform.rotation=Quaternion.Euler(31,-36,0);
        sun.color=new Color(1,.925f,.80f);
        sun.intensity=1.65f;
        sun.shadows=LightShadows.Soft;
        var water=Shader.Find("DecadesOfSteam/WithamStudyWater");
        if(!water || !water.isSupported) throw new IOException("Study water shader unavailable");
        river.GetComponent<MeshRenderer>().sharedMaterial=Save(new Material(water),"Water.mat");
        EditorUtility.DisplayProgressBar("Witham","Planting the bend",.72f);
        Plant();
    }
    void Soften()
    {
        // Only alter a narrow margin on the copy. Retain the surveyed channel centre.
        float step=width/(data.heightmapResolution-1);
        int ix=Mathf.FloorToInt((1521-origin.x)/step), iz=Mathf.FloorToInt((-510-origin.z)/step);
        var h=data.GetHeights(ix,iz,680,130);
        for(int i=0;i<680;i++)
        {
            float x=origin.x+(ix+i)*step;
            float blend=Mathf.Clamp01(Mathf.Min(x-banks[0].x,banks[banks.Length-1].x-x)/12);
            for(int side=0;side<2;side++)
            {
                float bank=0;
                for(int j=-5;j<=5;j++) bank+=Bank(x+j*1.5f,side)/11;
                float sign=side==0?1:-1;
                bank=sign>0?Mathf.Min(bank-2.7f,Bank(x,side)-1):Mathf.Max(bank+2.7f,Bank(x,side)+1);
                for(int k=0;k<130;k++)
                {
                    float dist=sign*(origin.z+(iz+k)*step-bank);
                    if(dist < -3 || dist > 5) continue;
                    float target=Water+Mathf.Max(-.25f,dist*.27f);
                    float weight=blend*(1-Mathf.SmoothStep(0,1,Mathf.Abs(dist)/(dist<0?3:5)));
                    h[k,i]=Mathf.Lerp(h[k,i],(target-origin.y)/data.size.y,weight);
                }
            }
        }
        data.SetHeights(ix,iz,h);
    }
    TerrainLayer Layer(string name,Color dark,Color light,float tile)
    {
        const int n=256;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++)
        {
            float a=x*2*Mathf.PI/n,b=y*2*Mathf.PI/n;
            float v=.49f+.13f*Mathf.Sin(7*a+3*b+2*Mathf.Sin(4*b))+.08f*Mathf.Cos(15*b-8*a)+R(-.31f,.31f);
            pixels[y*n+x]=Color.Lerp(dark,light,v);
        }
        tex.SetPixels32(pixels); tex.Apply(); tex.anisoLevel=4;
        Save(tex,name+".asset");
        return Save(new TerrainLayer {diffuseTexture=tex,tileSize=Vector2.one*tile,smoothness=.04f},name+".terrainlayer");
    }
    void Paint()
    {
        data.terrainLayers=new[]{
            Layer("Pasture",new Color(.22f,.29f,.12f),new Color(.53f,.57f,.29f),4.2f),
            Layer("Meadow",new Color(.35f,.37f,.16f),new Color(.68f,.62f,.33f),6.1f),
            Layer("Silt",new Color(.18f,.13f,.09f),new Color(.49f,.39f,.24f),2.6f)};
        const int n=1024;
        data.alphamapResolution=n;
        var weights=new float[n,n,3];
        for(int j=0;j<n;j++) for(int i=0;i<n;i++)
        {
            float x=origin.x+i*width/(n-1),z=origin.z+j*width/(n-1);
            float grass=Mathf.Clamp01(Noise(x*.014f,z*.014f)*1.5f-.26f+ .28f*(Noise(x*.063f,z*.063f)-.5f));
            float mud=0;
            if(x>1523 && x<2313 && z>-515 && z<-345)
            {
                float d=Mathf.Max(z-Bank(x,0),Bank(x,1)-z);
                mud=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-2,4,d));
            }
            weights[j,i,0]=grass*(1-mud); weights[j,i,1]=(1-grass)*(1-mud); weights[j,i,2]=mud;
        }
        data.SetAlphamaps(0,0,weights);
    }
    readonly List<Vector3> verts=new List<Vector3>();
    readonly List<Vector2> uv=new List<Vector2>();
    readonly List<int> faces=new List<int>();
    void V(Vector3 p,int shade) { verts.Add(p); uv.Add(new Vector2((shade+.5f)/8,.5f)); }
    void Tri(int a,int b,int c) { faces.Add(a);faces.Add(b);faces.Add(c); }
    void Stem(Vector3 root,Vector3 end,float radius,int shade)
    {
        var dir=(end-root).normalized;
        var a=Vector3.Cross(dir,Vector3.right).normalized*radius;
        var b=Vector3.Cross(dir,a);
        int start=verts.Count;
        for(int j=0;j<6;j++)
        {
            var off=a*Mathf.Cos(j*Mathf.PI/3)+b*Mathf.Sin(j*Mathf.PI/3);
            V(root+off,shade); V(end+off*.48f,shade);
            int u=start+j*2,w=start+(j+1)%6*2;
            Tri(u,w,u+1); Tri(u+1,w,w+1);
        }
    }
    // Irregular lobes with shared vertices for soft canopy lighting.
    void Crown(Vector3 p,float r,int shade)
    {
        int start=verts.Count;
        V(p-Vector3.up*r*.8f,shade);
        for(int y=-1;y<=1;y++) for(int j=0;j<8;j++)
        {
            float a=j*Mathf.PI/4+y*.27f;
            float w=R(.78f,1.16f)*r*(y==0?1:.76f);
            V(p+new Vector3(Mathf.Cos(a)*w,(.49f*y+R(-.13f,.13f))*r,Mathf.Sin(a)*w),shade);
        }
        V(p+Vector3.up*r*.93f,shade);
        for(int j=0;j<8;j++)
        {
            int a=start+1+j,b=start+1+(j+1)%8;
            Tri(start,a,b); Tri(start+25,b+16,a+16);
            for(int k=0;k<2;k++,a+=8,b+=8){ Tri(a,a+8,b); Tri(b,a+8,b+8); }
        }
    }
    void Tree(Vector3 p,float h)
    {
        p.y-=.35f;
        Stem(p,p+Vector3.up*h*.75f,h*.034f,0);
        for(int j=0;j<9;j++)
        {
            float a=j*2.4f;
            var end=p+new Vector3(Mathf.Cos(a)*.19f,.50f+.045f*j,Mathf.Sin(a)*.19f)*h;
            Stem(p+Vector3.up*h*(.26f+.04f*j),end,h*.013f,0);
            Crown(end,h*R(.13f,.23f),j<4?1:2);
            for(int k=0;k<5;k++) Crown(end+new Vector3(R(-.13f,.13f),R(-.07f,.13f),R(-.13f,.13f))*h,h*R(.07f,.14f),rng.Next(1,4));
        }
        Crown(p+Vector3.up*h*.88f,h*.2f,3);
    }
    void Tuft(Vector3 p,float h,int count)
    {
        for(int i=0;i<count;i++)
        {
            float a=R(0,6.283f);
            var off=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var root=p+off*R(.02f,.22f)-Vector3.up*.08f;
            var span=Vector3.Cross(Vector3.up,off)*R(.012f,.035f);
            int j=verts.Count;
            V(root-span,4); V(root+span,4);
            V(root+off*h*R(.05f,.4f)+Vector3.up*h*R(.65f,1.25f),rng.Next(5,8));
            Tri(j,j+1,j+2);
        }
    }
    void Plant()
    {
        var palette=new Texture2D(8,1,TextureFormat.RGBA32,false){ filterMode=FilterMode.Point };
        var colours=new Color[8];
        int index=0;
        foreach(var hex in new[]{"#594332","#354624","#536831","#74843E","#4D5725","#879348","#B49D55","#A5AA62"})
            ColorUtility.TryParseHtmlString(hex,out colours[index++]);
        palette.SetPixels(colours); palette.Apply();
        Save(palette,"HedgerowColours.asset");
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap",palette); mat.SetFloat("_Smoothness",.06f); mat.SetFloat("_Cull",0);
        Save(mat,"Foliage.mat");
        var root=new GameObject("Witham planting - illustrative");
        for(int section=0;section<8;section++)
        {
            float begin=1530+section*96;
            for(int side=0;side<2;side++)
            {
                float sign=side==0?1:-1;
                for(float x=begin;x<begin+96;x+=.32f)
                {
                    float bank=Bank(x,side);
                    if(Noise(x*.072f,side*13)>.38f)
                    {
                        for(int k=0;k<2;k++)
                        {
                            float z=bank+sign*R(-2.8f,.6f);
                            float y=Height(x,z);
                            if(y>3.01f && y<4.7f) Tuft(new Vector3(x,y,z),R(.75f,1.68f),8);
                        }
                    }
                    for(int k=0;k<3;k++)
                    {
                        float z=bank+sign*R(.3f,10);
                        Tuft(new Vector3(x,Height(x,z),z),R(.26f,.65f),5);
                    }
                }
                float distance=side==0?24:34;
                for(float x=begin;x<begin+96;x+=1.15f)
                {
                    float z=Bank(x,side)+sign*(distance+2*Mathf.Sin(x*.035f));
                    float y=Height(x,z);
                    if(y<3.9f || Noise(x*.038f,side*5)<.31f) continue;
                    Crown(new Vector3(x,y+.67f,z),R(.94f,1.58f),rng.Next(1,4));
                }
                for(int i=0;i<6;i++)
                {
                    float x=begin+R(1,95),z=Bank(x,side)+sign*R(7,45);
                    float y=Height(x,z);
                    if(y>4) Tree(new Vector3(x,y,z),R(6,14));
                }
            }
            var mesh=new Mesh { indexFormat=IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            Save(mesh,"Planting"+section+".asset");
            var group=new GameObject("Bank "+section,typeof(MeshFilter),typeof(MeshRenderer));
            group.transform.SetParent(root.transform,false);
            group.GetComponent<MeshFilter>().sharedMesh=mesh;
            group.GetComponent<MeshRenderer>().sharedMaterial=mat;
            verts.Clear(); faces.Clear(); uv.Clear();
        }
    }
}
