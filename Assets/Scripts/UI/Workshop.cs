using UnityEngine;

namespace Autonomia
{
    // One scale and palette for the inventory, workstations and both sides of the field guide.
    internal static class Workshop
    {
        public static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        public static readonly Color Ink=Hex(0x202c30), Muted=Hex(0x435156), Edge=Hex(0x263336),
            Ivory=Hex(0xf4f5ea), Shadow=Hex(0x687579), Paper=Hex(0xc9ceca),
            Copper=Hex(0x92502c), Moss=Hex(0x215b44), Dark=Hex(0x334146), Gold=Hex(0xffcb71),
            Green=Hex(0x63d67c), Red=Hex(0x9c3928);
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
            GUI.Label(r,value,style);
        }

        /// <summary>One line of text, made smaller if it would run out of its box (long machine names in a panel's title).</summary>
        public static void TextToFit(Rect r,string value,int size,Color color,int align=0,bool bold=false)
        {
            var style=align>0?right:align<0?left:centre;
            style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            var content=new GUIContent(value);
            for(;size>11;size--)
            {
                style.fontSize=Mathf.Max(9,Mathf.RoundToInt(size*Scale));
                if(style.CalcSize(content).x<=r.width) break;
            }
            Text(r,value,size,color,align,bold);
        }

        public static void Bevel(Rect r,Color fill,bool inset=false)
        {
            float d=Mathf.Max(1,Mathf.Round(2*Scale));
            Fill(r,inset?Ivory:Edge);
            Fill(new Rect(r.x,r.y,r.width-d,r.height-d),inset?Shadow:Ivory);
            Fill(Inset(r,2),fill);
        }

        public static void Panel(Rect r,Color fill,Color accent)
        {
            Fill(new Rect(r.x+4*Scale,r.y+6*Scale,r.width,r.height),new Color(0,0,0,.32f));
            Fill(r,Edge);
            Bevel(Inset(r,2),fill);
            Fill(At(r,6,6,r.width/Scale-12,4),accent);
            for (int side=0;side<2;side++)
            {
                var bolt=At(r,side==0?8:r.width/Scale-15,r.height/Scale-15,7,7);
                Bevel(bolt,Shadow,true);
            }
        }

        public static void Icon(Rect r,ushort id)
        {
            if (ItemIcons.TryGet(id,out var uv))
                GUI.DrawTextureWithTexCoords(r,ItemIcons.Atlas,uv);
        }

        public static bool Button(Rect r,string label,bool active=false,bool enabled=true,int size=14)
        {
            var e=Event.current;
            bool hover=enabled && r.Contains(e.mousePosition);
            Bevel(r,!enabled?Hex(0xa6afae):active?Dark:hover?Hex(0xffe6ae):Hex(0xdce0db),active);
            Text(r,label,size,!enabled?Muted:active?Ivory:Ink,0,true);
            if (!hover || e.type!=EventType.MouseDown || e.button!=0) return false;
            e.Use();
            UiKit.PlayClick();
            return true;
        }

        public static void Meter(Rect r,float fraction,bool power=true)
        {
            Fill(r,Edge);
            var well=Inset(r,2);
            Fill(well,power?Hex(0x193e31):Hex(0x513f30));
            float w=well.width*Mathf.Clamp01(fraction);
            if (w<=0) return;
            Fill(new Rect(well.x,well.y,w,well.height),power?Green:Hex(0xe49a47));
            Fill(new Rect(well.x,well.y,w,well.height*.24f),power?Hex(0xaceda4):Gold);
            if(r.height<12*Scale)return;
            for (int i=1;i<10;i++)
                Fill(new Rect(well.x+well.width*i/10,well.y,Mathf.Max(1,Scale),well.height),new Color(0,0,0,.22f));
        }

        public static void Arrow(Rect r)
        {
            float p=Mathf.Max(2,Mathf.Round(3*Scale));
            float tip=Mathf.Round(r.xMax), cy=Mathf.Round(r.center.y);
            Fill(new Rect(r.x,cy-p,tip-r.x-4*p,2*p),Muted);
            for (int i=1;i<=5;i++)
                Fill(new Rect(tip-i*p,cy-i*p,p,2*i*p),Muted);
        }
    }
}
