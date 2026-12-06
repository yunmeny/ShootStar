using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Explicit rebuild only: editing the prefab never triggers automatic overwrites.
public static class RunUpgradePrefabBuilder
{
    const string Folder = "Assets/Resources/UI";
    [MenuItem("Tools/ShootStar/Rebuild Upgrade UI Prefab")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        var panel = Draw("UpgradePanel", 128, 128, false);
        var stars = Draw("RefitStarfield", 960, 540, true);
        var root = new GameObject("RunUpgradeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        try
        {
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scale = root.GetComponent<CanvasScaler>(); scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920,1080); scale.matchWidthOrHeight = .5f;
            var back = Box("Backdrop", root.transform, 0,0,1,1,new Color(1f,1f,1f,.68f),stars);
            Label("Terminal", back, .065f,.91f,.8f,.96f,18,"S H O O T S T A R    /    F L E E T   R E F I T",new Color(.35f,.8f,.87f));
            Label("Heading",back,.065f,.8f,.94f,.9f,44,"战地改装 / 选择组件",Color.white);
            Label("Instruction",back,.065f,.73f,.94f,.79f,23,"回收舰船组件  /  选择一项改装后继续",new Color(.6f,.73f,.8f));

            Box("HeaderLine",back,.065f,.715f,.935f,.717f,new Color(.2f,.6f,.7f));
            var cards = Rect("Choices",back,.15f,.25f,.85f,.70f);
            for(int i=0;i<3;i++)
            {
                float x=i/3f;
                var card=Box("Upgrade"+(i+1),cards,x+.024f,0,x+.309f,1,new Color(1f,1f,1f,.94f),panel);
                card.gameObject.AddComponent<CanvasGroup>();
                var shadow=card.gameObject.AddComponent<UnityEngine.UI.Shadow>(); shadow.effectColor=new Color(0,0,0,.6f); shadow.effectDistance=new Vector2(6,-9);
                var button=card.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic=card.GetComponent<UnityEngine.UI.Image>();
                var c=button.colors;c.normalColor=Color.white;c.highlightedColor=new Color(.55f,1,1);c.selectedColor=c.highlightedColor;c.pressedColor=new Color(.25f,.7f,.85f);c.disabledColor=new Color(.65f,.72f,.8f);button.colors=c;
                Label("Index",card,.07f,.83f,.9f,.95f,19,"0"+(i+1)+"    /    MODULE",new Color(1,.73f,.3f));
                Box("Accent",card,.07f,.79f,.24f,.795f,new Color(.3f,.86f,.93f));
                var text=Label("Description",card,.07f,.16f,.93f,.75f,27,"<color=#67E4ED>等级 1 / 5</color>\n\n<b>舰船组件</b>\n\n选择并安装回收的组件，强化当前舰船。",Color.white);
                text.enableAutoSizing=true;text.fontSizeMin=19;text.fontSizeMax=27;
                Label("Install",card,.07f,.035f,.93f,.12f,17,"选择组件    /    INSTALL  →",new Color(.4f,.8f,.86f));
            }
            Box("SummaryPanel",back,.065f,.055f,.935f,.165f,new Color(.025f,.065f,.10f,.7f));
            Label("RunSummary",back,.08f,.065f,.92f,.155f,21,"本局改装记录 / 舰船状态",new Color(.72f,.84f,.9f));
            AddRefreshButton(back);
            Core.UI.UISelectionBorder.AttachToControls(root);
            RunUpgradePrefabExtraction.NestCards(root);
            PrefabUtility.SaveAsPrefabAsset(root,Folder+"/RunUpgradeCanvas.prefab");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
    }
    public static void AddRefreshButton(Transform back)
    {
        var old = back.Find("RefreshButton");
        if (old) Object.DestroyImmediate(old.gameObject);
        if (!back.Find("RefreshBudget"))
            Label("RefreshBudget",back,.73f,.735f,.935f,.795f,21,"本局刷新  3 / 3",new Color(.6f,1f,1f));
        var icon = DrawRefreshIcon();
        for (int i = 0; i < 3; i++)
        {
            var card = back.Find("Choices/Upgrade" + (i + 1));
            var existing = card.Find("RefreshButton");
            if (existing) Object.DestroyImmediate(existing.gameObject);
            var rect = Box("RefreshButton",card,.5f,0f,.5f,0f,new Color(.04f,.18f,.24f,.95f));
            rect.sizeDelta = new Vector2(68f, 56f);
            rect.anchoredPosition = new Vector2(0f, -42f);
            rect.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = rect.GetComponent<UnityEngine.UI.Image>();
            var colors = button.colors;
            colors.highlightedColor = new Color(.5f,1f,1f); colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(.25f,.3f,.35f); button.colors = colors;
            var image = Box("RefreshIcon",rect,.15f,.15f,.85f,.85f,new Color(.45f,1f,1f),icon).GetComponent<UnityEngine.UI.Image>();
            image.preserveAspect = true;
        }
    }

    static Sprite DrawRefreshIcon()
    {
        const int size = 96;
        var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
        var pixels = new Color[size*size];
        // Supersampled circular arrow: transparent background, thick ring and triangular tip.
        for (int y=0;y<size;y++) for (int x=0;x<size;x++)
        {
            float coverage=0;
            for(int sy=0;sy<4;sy++) for(int sx=0;sx<4;sx++)
            {
                float px=x+(sx+.5f)/4f-48f, py=y+(sy+.5f)/4f-48f;
                float radius=Mathf.Sqrt(px*px+py*py);
                float angle=Mathf.Atan2(py,px)*Mathf.Rad2Deg;
                bool ring=radius>=25 && radius<=35 && (angle<=20 || angle>=85);
                // Clockwise arrow tip at the upper-right end of the ring.
                bool tip=px>=17 && px<=43 && py>=3 && py<=29 && py<=46-px && py>=px-26;
                if(ring||tip)coverage+=1f/16f;
            }
            pixels[y*size+x]=new Color(1,1,1,coverage);
        }
        texture.SetPixels(pixels);texture.Apply();
        string path=Folder+"/RefreshIcon.png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
        importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static RectTransform Rect(string n,Transform p,float x,float y,float xx,float yy)
    {
        var r=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);
        r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(xx,yy);r.offsetMin=r.offsetMax=Vector2.zero;return r;
    }
    static RectTransform Box(string n,Transform p,float x,float y,float xx,float yy,Color c,Sprite s=null)
    {
        var r=Rect(n,p,x,y,xx,yy);var im=r.gameObject.AddComponent<UnityEngine.UI.Image>();im.color=c;im.sprite=s;
        if(s && s.border!=Vector4.zero) im.type=UnityEngine.UI.Image.Type.Sliced;
        im.raycastTarget=n=="Backdrop"||n.StartsWith("Upgrade");return r;
    }
    static TextMeshProUGUI Label(string n,Transform p,float x,float y,float xx,float yy,float size,string value,Color c)
    {
        var t=Rect(n,p,x,y,xx,yy).gameObject.AddComponent<TextMeshProUGUI>();t.font=Resources.Load<TMP_FontAsset>("Fonts/Text");
        t.fontStyle=FontStyles.Bold;t.fontSize=size;t.text=value;t.color=c;t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;return t;
    }
    // Original geometric artwork: a nine-sliced circuit frame and a quiet star-map backdrop.
    static Sprite Draw(string name,int w,int h,bool space)
    {
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);var pixels=new Color[w*h];var random=new System.Random(731);
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)
        {
            float glow=1-Mathf.Clamp01(Vector2.Distance(new Vector2(x/(float)w,y/(float)h),new Vector2(.7f,.6f)));
            Color c=space?new Color(.012f+.015f*glow,.025f+.035f*glow,.05f+.065f*glow):new Color(.035f,.085f,.13f,.94f);
            if(space){if(x%80==0||y%80==0)c+=new Color(.009f,.018f,.023f);if(random.NextDouble()<.0015)c=new Color(.25f,.45f,.55f);}
            else {int edge=Mathf.Min(x,y,w-1-x,h-1-y);if(edge==1||edge==2)c=new Color(.15f,.4f,.49f);if(edge==5)c=new Color(.06f,.18f,.24f);if(y>h-5&&x<30)c=new Color(.3f,.85f,.9f);}
            pixels[y*w+x]=c;
        }
        tex.SetPixels(pixels);tex.Apply();string path=Folder+"/"+name+".png";File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
        importer.spriteBorder=space?Vector4.zero:new Vector4(12,12,12,12);importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
