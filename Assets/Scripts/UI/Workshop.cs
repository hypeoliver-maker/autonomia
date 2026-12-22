using UnityEngine;

namespace Autonomia
{
    // One scale and palette for the inventory, workstations and both sides of the field guide.
    // The look itself (glass, rounded corners) is in Glass.cs.
    internal static class Workshop
    {
        public static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        public static readonly Color Ink=Glass.Text, Muted=Glass.Soft, Edge=new Color(0f,.04f,.08f,.62f),
            Ivory=Color.white, Shadow=new Color(.50f,.82f,1f,.22f), Paper=new Color(1f,1f,1f,.07f),
            Copper=Glass.Orange, Moss=Glass.Green, Dark=new Color(.01f,.06f,.12f,.62f), Gold=Glass.Gold,
            Green=Glass.Green, Red=Glass.Red, Cyan=Glass.Cyan;
        public static float Scale { get; private set; }
        static GUIStyle left, centre, right;

        public static void Begin(float scale)
        {
            Scale=scale;
            if (left!=null) return;
            left=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleLeft, padding=new RectOffset(),
                richText=true, wordWrap=false, clipping=TextClipping.Clip };
            centre=new GUIStyle(left) { alignment=TextAnchor.MiddleCenter };
            right=new GUIStyle(left) { alignment=TextAnchor.MiddleRight };
        }

        public static Rect At(Rect r, float x, float y, float w, float h) =>
            new Rect(r.x+x*Scale,r.y+y*Scale,w*Scale,h*Scale);

        public static Rect Inset(Rect r, float n)
        {
            float d=Mathf.Max(1f,Mathf.Round(n*Scale));
            return new Rect(r.x+d,r.y+d,r.width-2*d,r.height-2*d);
        }

        public static void Fill(Rect r,Color color) => UiKit.Fill(r,color);

        public static void Text(Rect r,string value,int size=15,Color? color=null,int align=0,bool bold=false)
        {
            var style=align>0?right:align<0?left:centre;
            style.fontSize=Mathf.Max(9,Mathf.RoundToInt(size*Scale));
            style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            style.normal.textColor=color??Ink;
            style.hover.textColor=style.normal.textColor;
            GUI.Label(r,value,style);
        }

        /// <summary>One line of text, made smaller if it would run out of its box (long machine names in a panel's title).</summary>
        public static void TextToFit(Rect r,string value,int size,Color color,int align=0,bool bold=false)
        {
            var style=align>0?right:align<0?left:centre;
            style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            var content=new GUIContent(value);
            for(;size>10;size--)
            {
                style.fontSize=Mathf.Max(9,Mathf.RoundToInt(size*Scale));
                if(style.CalcSize(content).x<=r.width) break;
            }
            Text(r,value,size,color,align,bold);
        }

        /// <summary>A small rounded surface: a slot or a well (inset) or a raised block.</summary>
        public static void Bevel(Rect r,Color fill,bool inset=false)
        {
            float radius=Mathf.Min(8f*Scale,r.height*.3f);
            Glass.Box(r,fill,radius);
            Glass.Ring(r,inset?new Color(.62f,.86f,1f,.26f):new Color(.62f,.86f,1f,.42f),Mathf.Max(1f,Scale),radius);
        }

        /// <summary>A window. shell is ignored since the glass look (every window has the same body); accent marks its kind.</summary>
        public static void Panel(Rect r,Color accent) => Glass.Panel(r,accent,Scale);

        public static void Icon(Rect r,ushort id)
        {
            if (ItemIcons.TryGet(id,out var uv))
                GUI.DrawTextureWithTexCoords(r,ItemIcons.Atlas,uv);
        }

        public static bool Button(Rect r,string label,bool active=false,bool enabled=true,int size=14)
        {
            var e=Event.current;
            bool hover=enabled && r.Contains(e.mousePosition);
            float radius=Mathf.Min(9f*Scale,r.height*.4f);
            Glass.Box(r,!enabled?new Color(1f,1f,1f,.035f):active?Glass.A(Glass.Cyan,.42f):hover?Glass.A(Glass.Cyan,.26f):new Color(.55f,.80f,1f,.11f),radius);
            Glass.Ring(r,!enabled?new Color(.6f,.8f,1f,.14f):active||hover?Glass.Cyan:new Color(.62f,.86f,1f,.34f),Mathf.Max(1f,Scale),radius);
            if (label.Length>0) Text(r,label,size,!enabled?Glass.A(Glass.Soft,.5f):Ink,0,true);
            if (!hover || e.type!=EventType.MouseDown || e.button!=0) return false;
            e.Use();
            UiKit.PlayClick();
            return true;
        }

        public static void Meter(Rect r,float fraction,bool power=true)
        {
            float radius=r.height*.5f;
            Glass.Box(r,new Color(0f,.05f,.10f,.66f),radius);
            Glass.Ring(r,new Color(.62f,.86f,1f,.28f),Mathf.Max(1f,Scale),radius);
            var well=Inset(r,2);
            float w=well.width*Mathf.Clamp01(fraction);
            if (w<=0) return;
            var bar=new Rect(well.x,well.y,Mathf.Max(w,Mathf.Min(well.height,well.width)),well.height);
            Glass.Box(bar,power?Glass.Green:Glass.Orange,well.height*.5f);
            Glass.Box(new Rect(bar.x+2*Scale,bar.y+Scale,Mathf.Max(0,bar.width-4*Scale),bar.height*.3f),new Color(1f,1f,1f,.35f),well.height*.2f);
        }

        public static void Arrow(Rect r)
        {
            float p=Mathf.Max(2,Mathf.Round(3*Scale));
            float tip=Mathf.Round(r.xMax), cy=Mathf.Round(r.center.y);
            var c=Glass.A(Glass.Cyan,.9f);
            Glass.Box(new Rect(r.x,cy-p,tip-r.x-4*p,2*p),c,p);
            for (int i=1;i<=5;i++)
                Fill(new Rect(tip-i*p,cy-i*p,p,2*i*p),c);
        }
    }
}
