using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Words;

namespace ToDoList.Planner
{
    internal static class Ink
    {
        public static Color C(int rgb) => new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);
        public static readonly Color Back=C(0x282A2C), Side=C(0x191B1D), Head=C(0x292B2D),
            Tile=C(0x202224), Hover=C(0x414345), Line=C(0x585A5D), Dim=C(0xBBBBBB),
            Pale=C(0xF2F2F2), Mint=C(0xD0D4D8), Gold=C(0xEFCE79), Red=C(0xFF6464),
            Selected=C(0x46505A), Orange=C(0xFFA244), Dark=C(0x17191B);
        public static readonly Color[] Swatches={C(0xB9C1CC),C(0x85BBF4),Gold,C(0xBBABF3),Red,C(0xB9D68D)};
        public static Color Priority(int p) => p==2 ? Red : p==1 ? Gold : Dim;
        public static string PriorityName(int p) => T(p==2 ? "Urgent" : p==1 ? "Important" : "Normal");
        public static string Span(int hours) => ClockText.Duration(hours*2500L);

        private static readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
        public static void Icon(Rect r,string id,Color tint)
        {
            if(id=="Mail"){
                float h=r.height*.70f,y=r.center.y-h/2,th=Math.Max(1.4f,r.width*.09f);
                Box(new Rect(r.x,y,r.width,th),tint);
                Box(new Rect(r.x,y+h-th,r.width,th),tint);
                Box(new Rect(r.x,y,th,h),tint);Box(new Rect(r.xMax-th,y,th,h),tint);
                var mid=new Vector2(r.center.x,y+h*.61f);
                Widgets.DrawLine(new Vector2(r.x+1,y+1),mid,tint,th);
                Widgets.DrawLine(mid,new Vector2(r.xMax-1,y+1),tint,th);
                return;
            }
            if (!textures.TryGetValue(id,out var tex)) textures[id]=tex=ContentFinder<Texture2D>.Get("UI/ToDoList/"+id);
            Color old=GUI.color;
            GUI.color=tint;
            GUI.DrawTexture(r,tex);
            GUI.color=old;
        }
        public static void ChannelIcon(Rect r,string id,Color tint)
        {
            if(id!="BellMail"){Icon(r,id,tint);return;}
            Icon(r,"Bell",tint);r.x+=r.width+2;Icon(r,"Mail",tint);
        }
        public static void Box(Rect r, Color c) => Widgets.DrawBoxSolid(r,c);
        public static void Tip(Rect r,string text)
        {
            if(!string.IsNullOrEmpty(text) && Mouse.IsOver(r)) TooltipHandler.TipRegion(r,text);
        }
        public static void Label(Rect r,string s,Color color,GameFont font=GameFont.Small,TextAnchor align=TextAnchor.MiddleLeft,bool wrap=false)
        {
            if (r.width<2 || string.IsNullOrEmpty(s)) return;
            var f=Text.Font;var a=Text.Anchor;var c=GUI.color;bool w=Text.WordWrap;
            Text.Font=font; Text.Anchor=align;Text.WordWrap=wrap;GUI.color=color;
            if (!wrap && Text.CalcSize(s).x>r.width) { Tip(r,s); s=s.Truncate(r.width); }
            Widgets.Label(r,s);
            Text.Font=f;Text.Anchor=a;Text.WordWrap=w;GUI.color=c;
        }
        public static float Height(string s,float w)
        {
            var f=Text.Font;var old=Text.WordWrap;
            Text.Font=GameFont.Small;Text.WordWrap=true;
            float h=Text.CalcHeight(s,Math.Max(20,w));
            Text.Font=f;Text.WordWrap=old;return (float)Math.Ceiling(h);
        }
        public static bool Hit(Rect r) => Widgets.ButtonInvisible(r);
        public static bool Tool(Rect r,string icon,string tip,Color color,float size=18)
        {
            if (Mouse.IsOver(r)) Box(r,Hover);
            Icon(new Rect(r.center.x-size/2,r.center.y-size/2,size,size),icon,color);
            Tip(r,tip);
            return Hit(r);
        }
        public static bool Locate(Rect r,Entry task,float size=18,Color? tint=null)
            => Tool(r,"Locate",Mouse.IsOver(r)?task.JumpTip():null,tint??Mint,size) && task.Jump();
        public static bool Button(Rect r,string label,bool primary=false,string icon=null,bool active=false)
        {
            if(icon==null) return Widgets.ButtonText(r,label);
            bool clicked=Widgets.ButtonText(r,string.Empty);
            var oldFont=Text.Font;
            Text.Font=GameFont.Small;
            float extra=icon=="BellMail"?20:0;
            float width=Math.Min(r.width-36-extra,(float)Math.Ceiling(Text.CalcSize(label).x)+2);
            Text.Font=oldFont;
            float left=(float)Math.Round(r.center.x-(width+24+extra)*.5f);
            ChannelIcon(new Rect(left,r.center.y-9,18,18),icon,active ? Gold : Pale);
            left+=extra;
            Label(new Rect(left+24,r.y,r.xMax-left-29,r.height),label,Pale);
            return clicked;
        }
        public static bool Check(Rect r,bool done)
        {
            Rect mark=new Rect(r.center.x-9,r.center.y-9,18,18);
            Widgets.CheckboxDraw(mark.x-2,mark.y-2,done,false,22);
            Tip(r,T(done?"Reopen":"Complete"));
            return Hit(r);
        }
        public static string Field(Rect r,string name,string value,string hint,int max)
        {
            var f=Text.Font;
            Text.Font=GameFont.Small;
            GUI.SetNextControlName(name);
            var updated=Widgets.TextField(r,value,max);
            if (string.IsNullOrEmpty(updated) && !string.IsNullOrEmpty(hint))
                Label(new Rect(r.x+9,r.y,r.width-14,r.height),hint,Dim);
            if(GUI.GetNameOfFocusedControl()==name) Box(new Rect(r.x,r.yMax-2,r.width,2),Mint);
            Text.Font=f;
            return updated;
        }
        public static bool Enter(string control)
        {
            var ev=Event.current;
            if(ev.type!=EventType.KeyDown || (ev.keyCode!=KeyCode.Return && ev.keyCode!=KeyCode.KeypadEnter) ||
                GUI.GetNameOfFocusedControl()!=control || !string.IsNullOrEmpty(Input.compositionString)) return false;
            ev.Use();
            return true;
        }
        public static void Menu(List<FloatMenuOption> options) => Find.WindowStack.Add(new FloatMenu(options));
        public static void Confirm(string msg,Action yes) => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(msg,yes,true));
        public static void Reject(string key) => Messages.Message(T(key),MessageTypeDefOf.RejectInput,false);
        public static void Progress(Rect bar,int finished,int total,Color color)
        {
            Box(bar,Line);
            if(total>0 && finished>0) Box(new Rect(bar.x,bar.y,bar.width*finished/total,bar.height),color);
        }
        public static void Frame(Rect r)
        {
            Widgets.DrawWindowBackground(r);
            Box(new Rect(12,55,r.width-24,1),Line);
        }
    }

    internal abstract class Sheet : Window
    {
        protected override float Margin => 0;
        protected Sheet()
        {
            doWindowBackground=false;
            closeOnAccept=false;closeOnClickedOutside=false;
            absorbInputAroundWindow=true;
            draggable=true;
            preventCameraMotion=true;
        }
        protected void Header(Rect r,string title)
        {
            Ink.Frame(r);
            Ink.Icon(new Rect(17,13,30,30),"Checklist",Color.white);
            Ink.Label(new Rect(58,0,r.width-110,55),title,Ink.Pale,GameFont.Medium);
            if(Widgets.ButtonImage(new Rect(r.width-35,15,22,22),TexButton.CloseXSmall,true,T("Close"))) Close();
        }
        protected void Footer(Rect r,Action save,string label="Save")
        {
            if(Ink.Button(new Rect(r.width-250,r.height-52,104,34),T("Cancel"))) Close();
            if(Ink.Button(new Rect(r.width-138,r.height-52,118,34),T(label),true)) save();
        }
    }
}
