using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Ink;
using static ToDoList.Planner.Words;

namespace ToDoList.Planner
{
    internal sealed class PinPanel : Window
    {
        internal readonly Journal book;
        private const int MinWidth=230, MinHeight=144, GripSize=24;
        private const int TargetSize=32, TargetColumn=TargetSize+4;
        private enum Drag { None, Move, Resize }
        private Vector2 scroll,grab;
        private Drag drag;
        private bool adjusting;

        private void ToggleResize()
        {
            adjusting=!adjusting;
            if(adjusting) book.folded=false;
            drag=Drag.None;
        }
        private void StartDrag(Rect title,Rect grip)
        {
            var ev=UnityEngine.Event.current;
            if(ev==null || ev.type!=EventType.MouseDown || ev.button!=0) return;
            if(adjusting && !book.folded && Mouse.IsOver(grip)) drag=Drag.Resize;
            else if(Mouse.IsOver(title)) drag=Drag.Move;
            else return;
            grab=UI.MousePositionOnUIInverted-(drag==Drag.Resize?windowRect.max:windowRect.position);
            ev.Use();
        }
        private void DrawGrip(Rect grip)
        {
            var color=drag==Drag.Resize || Mouse.IsOver(grip) ? Pale : Dim;
            float x=grip.xMax-3,y=grip.yMax-3;
            for(int length=6;length<=18;length+=6)
                Widgets.DrawLine(new Vector2(x-length,y),new Vector2(x,y-length),color,1.4f);
            if(drag==Drag.None) Tip(grip,T("ResizeGrip"));
        }
        private struct Measure
        {
            public string title;
            public float width, height;
        }
        private readonly List<Measure> heights=new List<Measure>();
        private readonly List<Board> boards=new List<Board>();
        protected override float Margin => 0;
        public PinPanel(Journal journal)
        {
            book=journal;
            layer=WindowLayer.GameUI;draggable=false;doWindowBackground=false;
            drawShadow=false;forcePause=false;focusWhenOpened=false;preventCameraMotion=false;
            absorbInputAroundWindow=false;closeOnAccept=false;closeOnCancel=false;
            closeOnClickedOutside=false;doCloseX=false;drawInScreenshotMode=false;
            soundAppear=null;soundClose=null;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(UI.screenWidth,Math.Max(MinWidth,book.panelWidth)),
            book.folded ? 39 : Math.Min(UI.screenHeight,Math.Max(MinHeight,book.panelHeight)));
        protected override void SetInitialSizeAndPosition()
        {
            var size=InitialSize;
            Place(book.x<0?20:book.x,book.y<0?130:book.y,size);
        }
        private void Place(float x,float y,Vector2 size)
        {
            book.x=Mathf.Clamp(x,0,Math.Max(0,UI.screenWidth-size.x));
            book.y=Mathf.Clamp(y,0,Math.Max(0,UI.screenHeight-size.y));
            windowRect=new Rect(book.x,book.y,size.x,size.y);
        }
        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if(drag!=Drag.None){
                UpdateDrag(UI.MousePositionOnUIInverted,Input.GetMouseButton(0));
                return;
            }
            var size=InitialSize;
            float x=windowRect.x,y=windowRect.y;
            if(size!=windowRect.size){
                if(windowRect.xMax==UI.screenWidth)x=UI.screenWidth-size.x;
                if(windowRect.yMax==UI.screenHeight)y=UI.screenHeight-size.y;
            }
            Place(x,y,size);
        }
        private void UpdateDrag(Vector2 pointer,bool held)
        {
            // Keep the grab offset even when the pointer leaves the window.
            Vector2 point=pointer-grab;
            if(drag==Drag.Move) Place(point.x,point.y,InitialSize);
            else if(drag==Drag.Resize && adjusting && !book.folded)
            {
                var size=point-windowRect.position;
                int limitX=(int)Math.Floor(UI.screenWidth-windowRect.x);
                int limitY=(int)Math.Floor(UI.screenHeight-windowRect.y);
                book.panelWidth=Math.Max(MinWidth,Math.Min(limitX,(int)Math.Round(size.x)));
                book.panelHeight=Math.Max(MinHeight,Math.Min(limitY,(int)Math.Round(size.y)));
                Place(windowRect.x,windowRect.y,InitialSize);
            }
            if(!held) drag=Drag.None;
        }
        private void Open(Board b)
        {
            var panel=Find.WindowStack.WindowOfType<Planner>();
            if(panel==null) {panel=new Planner(book);Find.WindowStack.Add(panel);}
            panel.Select(b);
        }
        public override void DoWindowContents(Rect r)
        {
            float w=r.width;
            var resize=new Rect(w-70,4,30,30);
            var titleBar=new Rect(37,0,resize.x-39,38);
            var grip=new Rect(w-GripSize,r.height-GripSize,GripSize,GripSize);
            StartDrag(titleBar,grip);
            boards.Clear();
            int left=0;
            foreach(var board in book.boards)
                if(board.pinned) {boards.Add(board);left+=board.Active-board.Hidden;}
            var bg=Side;
            bg.a=1f-(PlannerMod.settings?.transparency??25)/100f;
            var border=Line;border.a=bg.a;
            Widgets.DrawBoxSolidWithOutline(r,bg,border,1);
            Box(new Rect(0,38,w,1),Line);
            if(Tool(new Rect(4,3,32,32),book.folded?"Next":"Down",T("Fold"),Mint,15))
            {
                book.folded=!book.folded;
                if(adjusting) ToggleResize();
            }
            Label(new Rect(39,0,titleBar.width-6,38),T("Title")+"  ·  "+left,Pale);
            if(Tool(resize,"Size",T(adjusting?"FinishResize":"Size"),adjusting?Color.white:Dim,19)) ToggleResize();
            if(Tool(new Rect(w-34,4,30,30),"Close",T("Hide"),Dim,16))book.showPins=false;
            if(book.folded || r.height<50) return;
            if(adjusting) DrawGrip(grip);
            float width=w-23;
            float height=0;
            int index=0;
            foreach(var b in boards)
            {
                bool partial=b.Partial;
                height+=39+(b.Hidden>0?23:0);
                foreach(var e in b.tasks) if(!e.done && (!partial || e.pinned)) height+=RowHeight(index++,e,width)+Extra(e);
            }
            if(heights.Count>index) heights.RemoveRange(index,heights.Count-index);
            index=0;
            // Reserve the corner only in adjustment mode, outside the scrollbar and task hitboxes.
            var outer=new Rect(4,42,w-6,r.height-42-(adjusting?GripSize:6));
            scroll.y=Math.Min(scroll.y,Math.Max(0,height-outer.height));
            Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,width,height));
            float y=0;
            foreach(var b in boards)
            {
                var title=new Rect(0,y,width,34);
                var tint=Swatches[b.color];
                if(Mouse.IsOver(title)) Box(title,Hover);
                Label(new Rect(9,y,width-72,34),b.Label,tint);
                int total=b.tasks.Count, finished=total-b.Active;
                Label(new Rect(width-60,y,58,34),finished+" / "+total,Dim,GameFont.Tiny,TextAnchor.MiddleRight);
                Progress(new Rect(8,y+32,width-8,2),finished,total,tint);
                Tip(title,T("OpenList"));
                if(Hit(title)) Open(b);
                y+=39;
                bool partial=b.Partial;
                int hidden=b.Hidden;
                foreach(var e in b.tasks)
                {
                    if(e.done || (partial && !e.pinned)) continue;
                    float titleH=heights[index++].height;
                    float h=titleH+Extra(e);
                    if(y+h>scroll.y && y<scroll.y+outer.height)
                    {
                        var row=new Rect(0,y,width,h);
                        if(Mouse.IsOver(row)) Box(row,Hover);
                        float right=e.Linked ? TargetColumn : 0;
                        var content=new Rect(36,y,width-39-right,h);
                        if(e.Linked)
                        {
                            // Keep the crosshair beside the visible title, clear of the task and the scrollbar.
                            float top=Mathf.Clamp(scroll.y,y,y+titleH-TargetSize);
                            var target=new Rect(width-TargetColumn,top,TargetSize,TargetSize);
                            Box(target,Tile);
                            Locate(target,e,22,Mouse.IsOver(target) ? Color.white : Gold);
                        }
                        float flag=e.priority>0 ? 19 : 0;
                        if(flag>0) Icon(new Rect(content.x,y+8,15,15),"Flag",Priority(e.priority));
                        Label(new Rect(content.x+flag,y,content.width-flag,titleH),Plain(e.title),Pale,GameFont.Small,TextAnchor.MiddleLeft,true);
                        float below=y+titleH-(e.Linked?0:2);
                        if(IconBook.Has(e)){IconBook.Strip(e,content.x,below,false);below+=25;}
                        ClockText.Draw(e,content.x,below,width-40,true);
                        if(Mouse.IsOver(content)) Tip(content,ClockText.Summary(e));
                        if(Hit(content)) Open(b);
                        if(Check(new Rect(0,y,35,titleH),false)) {e.Toggle(Journal.Now);book.Changed();}
                    }
                    y+=h;
                }
                if(hidden>0)
                {
                    var note=new Rect(12,y,width-17,22);
                    Label(note,With(hidden==1?"OneHidden":"Hidden",hidden.ToString()),Dim,GameFont.Tiny);
                    if(Hit(note))Open(b);
                    y+=23;
                }
            }
            Widgets.EndScrollView();
        }
        private static float Extra(Entry e) => IconBook.Extra(e)+21*ClockText.Lines(e)+(e.Timed || IconBook.Has(e)?5:0);
        private float RowHeight(int index,Entry e,float width)
        {
            float available=width-39-(e.Linked?TargetColumn:0)-(e.priority>0?19:0);
            if(index==heights.Count) heights.Add(default);
            var last=heights[index];
            if(last.title==e.title && last.width==available) return last.height;
            float h=Math.Max(33,Height(Plain(e.title),available)+10);
            heights[index]=new Measure{title=e.title,width=available,height=h};
            return h;
        }
    }
}
