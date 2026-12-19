using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Ink;
using static ToDoList.Planner.Words;

namespace ToDoList.Planner
{
    internal sealed class Planner : Sheet
    {
        private readonly Journal book;
        private Board board;
        private int scope, filter, order;
        private string query="", draft="";
        private Vector2 listScroll, scroll;
        private float[] heights=Array.Empty<float>();
        private bool focus;
        private List<Row> cache,visible;
        private Board cachedBoard;
        private int cachedMode,cachedSort,cachedFilter=-1,cachedRevision=-1,completed;
        private string cachedQuery;
        private List<Row> CurrentRows()
        {
            if(cache!=null && cachedRevision==book.revision && cachedBoard==board && cachedQuery==query &&
                cachedMode==scope && cachedSort==order) return cache;
            cachedRevision=book.revision;cachedBoard=board;cachedQuery=query;cachedMode=scope;cachedSort=order;
            cachedFilter=-1;
            cache=book.Rows(board,scope,2,order,query);
            completed=cache.Count(row=>row.task.done);
            return cache;
        }
        private List<Row> Filtered(List<Row> all)
        {
            if(cachedFilter!=filter)
            {
                cachedFilter=filter;
                visible=filter==2 ? all : all.Where(row=>row.task.done==(filter==1)).ToList();
            }
            return visible;
        }
        public Planner(Journal journal)
        {
            book=journal;
            board=book.boards[book.selected];
            absorbInputAroundWindow=false;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(940,UI.screenWidth-24),Math.Min(610,UI.screenHeight-88));
        private Board Destination => board ?? book.boards[book.selected];
        private string ScopeLabel(int id) => T(id==0 ? "AllTasks" : id==1 ? "Flagged" : "Reminders");
        private string SortLabel(int id) => T(id==0 ? "Manual" : id==1 ? "Priority" : "Time");
        internal void Select(Board value,int mode=0)
        {
            book.Changed();scope=mode; board=value;
            if(board!=null) book.selected=book.boards.IndexOf(board);
            filter=0;order=mode==2 ? 2 : mode==1 ? 1 : 0;
            query="";scroll=Vector2.zero;
        }
        private void MakeList(Board b)
        {
            Find.WindowStack.Add(new ListSheet(book,b,v=>{
                Select(v); if(b==null) listScroll.y=book.boards.Count*40;
            }));
        }
        private void ListMenu()
        {
            var b=board;
            var options=new List<FloatMenuOption>{
                new FloatMenuOption(T("EditList"),()=>MakeList(b)),
                new FloatMenuOption(T("Paste"),()=>Find.WindowStack.Add(new PasteSheet(b,()=>{Select(b);scroll.y=b.tasks.Count*200;})))
            };
            int i=book.boards.IndexOf(b);
            if(i>0) options.Add(new FloatMenuOption(T("Up"),()=>{Journal.Shift(book.boards,b,-1);book.selected=book.boards.IndexOf(b);}));
            if(i<book.boards.Count-1) options.Add(new FloatMenuOption(T("Down"),()=>{Journal.Shift(book.boards,b,1);book.selected=book.boards.IndexOf(b);}));
            if (b.tasks.Any(e=>e.done))
                options.Add(new FloatMenuOption(T("Clear"),()=>Confirm(With("ConfirmClear",b.Label),()=>{b.tasks.RemoveAll(e=>e.done);book.Changed();})));
            if(book.boards.Count>1)
                options.Add(new FloatMenuOption(T("DeleteList"),()=>Confirm(With("ConfirmList",b.Label),()=>{
                    book.boards.Remove(b);Select(book.boards[Math.Min(i,book.boards.Count-1)]);
                })));
            Menu(options);
        }
        private void Edit(Board b, Entry e)
        {
            Find.WindowStack.Add(new TaskSheet(book,b,e,e==null ? draft : "",v=>{
                if(e==null)
                {
                    draft="";Select(v);scroll.y=v.tasks.Count*200;
                }
                else if(v!=b && board!=null) Select(v);
            }));
        }
        private void QuickAdd()
        {
            if(string.IsNullOrWhiteSpace(draft)) { Edit(Destination,null);return; }
            var b=Destination;
            b.AddLines(draft); draft="";
            Select(b);scroll.y=b.tasks.Count*200;focus=true;
        }
        private void Sidebar(Rect r,float w)
        {
            Widgets.DrawMenuSection(new Rect(3,58,w-3,r.height-61));
            for(int i=0;i<3;i++)
            {
                var hit=new Rect(10,70+i*36,w-20,33);
                bool selected=board==null && scope==i;
                if(selected) Widgets.DrawHighlightSelected(hit);
                Widgets.DrawHighlightIfMouseover(hit);
                Icon(new Rect(hit.x+10,hit.y+7,18,18),i==0?"List":i==1?"Flag":"Bell",Pale);
                Label(new Rect(hit.x+37,hit.y,hit.width-42,33),ScopeLabel(i),selected ? Mint : Pale);
                if(Hit(hit)) Select(null,i);
            }
            Box(new Rect(18,187,w-36,1),Line);
            Label(new Rect(19,191,w-60,37),T("Lists"),Dim,GameFont.Tiny);
            if(Tool(new Rect(w-42,195,28,28),"Plus",T("NewList"),Mint)) MakeList(null);
            var outer=new Rect(8,231,w-12,r.height-296);
            var inner=new Rect(0,0,outer.width-17,book.boards.Count*39);
            Widgets.BeginScrollView(outer,ref listScroll,inner);
            for(int i=0;i<book.boards.Count;i++)
            {
                var b=book.boards[i];
                var hit=new Rect(0,i*39,inner.width,36);
                if(b==board) Widgets.DrawHighlightSelected(hit);
                Widgets.DrawHighlightIfMouseover(hit);
                if(b==board) Box(new Rect(0,hit.y,3,36),Swatches[b.color]);
                if(b.pinned) Icon(new Rect(9,hit.y+10,16,16),"Pin",Swatches[b.color]);
                else Box(new Rect(13,hit.y+14,8,8),Swatches[b.color]);
                Label(new Rect(32,hit.y,hit.width-69,36),b.Label,Pale);
                Label(new Rect(hit.width-35,hit.y,29,36),b.Active.ToString(),Dim,GameFont.Tiny,TextAnchor.MiddleRight);
                if(Hit(hit)) Select(b);
            }
            Widgets.EndScrollView();
            if(Button(new Rect(12,r.height-49,w-24,34),T("NewList"),false,"Plus")) MakeList(null);
        }
        private void Top(Rect r,float side)
        {
            Header(r,T("Title"));
            float sx=Math.Max(215,side+21), sw=Math.Min(340,r.width-sx-265);
            Icon(new Rect(sx,18,20,20),"Search",Dim);
            string next=Field(new Rect(sx+27,12,sw-27,32),"ToDoList_Search",query,T("Search"),90);
            if(query!=next){query=next;scroll.y=0;}
            if(query.Length>0 && Tool(new Rect(sx+sw+3,14,28,28),"Close",T("Reset"),Dim,14)) {query="";scroll.y=0;}
            bool on=book.showPins && book.boards.Any(b=>b.pinned);
            if(Tool(new Rect(r.width-233,11,34,34),"Settings",T("Settings"),Pale,21))
                PlannerMod.OpenSettings();
            var pin=new Rect(r.width-193,11,130,34);
            if(Button(pin,T("Panel"),false,"Eye",on)) book.TogglePanel();
            Tip(pin,T("PinHelp"));
        }
        public override void DoWindowContents(Rect r)
        {
            float side=(float)Math.Round(Math.Max(154,Math.Min(219,r.width*.235f)));
            Top(r,side);Sidebar(r,side);
            float x=side+20,w=r.width-x-20;
            var all=CurrentRows();
            int done=completed, open=all.Count-done;
            Color accent=board==null ? Mint : Swatches[board.color];
            string title=board==null ? ScopeLabel(scope) : board.Label;
            float space=board==null ? w : w-181;
            Label(new Rect(x,67,space,36),title,Pale,GameFont.Medium);
            Label(new Rect(x,101,space,22),With("Progress",done+" / "+all.Count),Dim,GameFont.Tiny);
            if(board!=null)
            {
                if(Button(new Rect(x+w-173,77,130,34),T(board.pinned?"Pinned":"Pin"),false,"Pin",board.pinned))
                {
                    board.pinned=!board.pinned;
                    if(board.pinned) {book.showPins=true;book.folded=false;}
                }
                if(Tool(new Rect(x+w-36,77,36,34),"More",T("ListMenu"),Dim)) ListMenu();
            }
            Progress(new Rect(x,132,w,4),done,all.Count,accent);
            bool submit=Enter("ToDoList_Quick");
            draft=Field(new Rect(x,151,w-136,36),"ToDoList_Quick",draft,With("Quick",Destination.Label),180);
            if(focus && Event.current.type==EventType.Repaint) {GUI.FocusControl("ToDoList_Quick");focus=false;}
            if(Button(new Rect(x+w-128,151,88,36),T("Add"),true,"Plus") || submit) QuickAdd();
            if(Tool(new Rect(x+w-35,151,35,36),"Edit",T("Detailed"),Mint)) Edit(Destination,null);
            forcePause=PlannerSettings.Pause && draft.Length>0 && GUI.GetNameOfFocusedControl()=="ToDoList_Quick";
            float gap=(float)Math.Floor(Math.Min(122,(w-146)/3));
            Widgets.DrawMenuSection(new Rect(x,232,w,r.height-266));
            for(int i=0;i<3;i++)
            {
                var region=new Rect(x+gap*i,198,gap+1,35);
                bool current=filter==i;
                int count=i==0 ? open : i==1 ? done : all.Count;
                Widgets.DrawMenuSection(region);
                if(current)
                    Box(new Rect(region.x+1,region.yMax-2,region.width-2,3),Widgets.MenuSectionBGFillColor);
                else
                    Box(new Rect(region.x+1,region.y+1,region.width-2,region.height-2),Mouse.IsOver(region)?Hover:Side);
                Label(region,T(i==0?"Open":i==1?"Done":"All")+"  "+count,current ? Pale : Dim,GameFont.Small,TextAnchor.MiddleCenter);
                if(Hit(region)) {filter=i;scroll.y=0;}
            }
            if(Button(new Rect(x+w-136,198,136,34),SortLabel(order),false,"Sort"))
            {
                var opts=new List<FloatMenuOption>();
                for(int i=0;i<3;i++) {int id=i;opts.Add(new FloatMenuOption(SortLabel(i),()=>{order=id;scroll.y=0;}));}
                Menu(opts);
            }
            var rows=Filtered(all);
            var outer=new Rect(x+7,241,w-14,r.height-284);
            bool offerPaste=board!=null && board.NoOpenTasks;
            float pasteY=outer.yMax-34;
            if(rows.Count==0)
            {
                bool fresh=offerPaste && board.tasks.Count==0;
                bool caughtUp=filter==0 && open==0 && all.Count>0 && string.IsNullOrWhiteSpace(query);
                float top=outer.center.y-58;
                Icon(new Rect(outer.center.x-19,top,38,38),fresh?"Checklist":"Check",fresh?Color.white:Mint);
                Label(new Rect(x,top+43,w,29),T(fresh?"Empty":caughtUp?"CaughtUp":"NoMatch"),Pale,GameFont.Small,TextAnchor.MiddleCenter);
                pasteY=top+81;
            }
            else
            {
                // Done and All can still contain archived rows. Keep the shortcut clear of them.
                if(offerPaste) outer.height-=39;
                DrawRows(outer,rows);
            }
            if(offerPaste && Button(new Rect(outer.center.x-82,pasteY,164,32),T("Paste"),false,"List"))
            {
                var destination=board;
                Find.WindowStack.Add(new PasteSheet(destination,()=>Select(destination)));
            }
            Label(new Rect(x,r.height-33,w,32),T("Hint"),Dim,GameFont.Tiny);
        }
        private void RowMenu(Row row)
        {
            var e=row.task;var b=row.board;
            var menu=new List<FloatMenuOption>{new FloatMenuOption(T("Edit"),()=>Edit(b,e))};
            if(book.boards.Count>1)
                menu.Add(new FloatMenuOption(T("Move"),()=>Menu(book.boards.Where(v=>v!=b).Select(v=>new FloatMenuOption(v.Label,()=>book.Put(b,e,v,e))).ToList())));
            menu.Add(new FloatMenuOption(T("DeleteTask"),()=>Confirm(With("ConfirmTask",Plain(e.title)),()=>{b.tasks.Remove(e);book.Changed();})));
            Menu(menu);
        }
        private void DrawRows(Rect viewport,List<Row> rows)
        {
            float width=viewport.width-18;
            bool manual=order==0 && board!=null && string.IsNullOrWhiteSpace(query);
            if(heights.Length<rows.Count) heights=new float[rows.Count+32];
            float total=0;
            for(int i=0;i<rows.Count;i++)
            {
                var e=rows[i].task;
                bool secondary=board==null || e.notes.Length>0 || e.Linked;
                float available=TitleWidth(e,width,manual);
                float h=e.MeasureTitle(available);
                heights[i]=Math.Max(48,h+20+(secondary?21:0)+IconBook.Extra(e)+ClockText.HeightFor(e,available));
                total+=heights[i]+5;
            }
            scroll.y=Math.Min(scroll.y,Math.Max(0,total-viewport.height));
            Widgets.BeginScrollView(viewport,ref scroll,new Rect(0,0,width,total));
            float y=0;
            for(int i=0;i<rows.Count;i++)
            {
                float h=heights[i];
                if(y+h>=scroll.y && y<=scroll.y+viewport.height) DrawRow(rows,i,new Rect(0,y,width,h),manual);
                y+=h+5;
            }
            Widgets.EndScrollView();
        }
        private static float TitleWidth(Entry e,float width,bool manual)
            => width-141-(manual?31:0)-(e.Linked?32:0);
        private void DrawRow(List<Row> rows,int i,Rect r,bool manual)
        {
            var row=rows[i];var b=row.board;var e=row.task;
            Box(r,Tile);
            Widgets.DrawHighlightIfMouseover(r);
            Box(new Rect(0,r.y,3,r.height),e.done ? Line : Swatches[b.color]);
            bool done=e.done;
            if(Check(new Rect(6,r.y,35,r.height),done)) {e.Toggle(Journal.Now);book.Changed();}
            if(Tool(new Rect(41,r.center.y-16,28,32),"Flag",PriorityName(e.priority)+" · "+T("Cycle"),e.done?Line:Priority(e.priority),16))
                {e.priority=(e.priority+1)%3;book.Changed();}
            float w=TitleWidth(e,r.width,manual);
            var name=new Rect(75,r.y,w,r.height);
            string detail=board==null ? b.Label : "";
            string more=e.Linked ? e.LinkLabel : "";
            if(e.notes.Length>0) more+=(more.Length>0?" · ":"")+Plain(e.notes).Replace('\n',' ');
            if(more.Length>0) detail+=(detail.Length>0?" · ":"")+more;
            float y=r.y+7;
            float titleH=e.MeasureTitle(w);
            Label(new Rect(name.x,y,w,titleH+4),Plain(e.title),done?Dim:Pale,GameFont.Small,TextAnchor.MiddleLeft,true);
            y+=titleH+5;
            if(detail.Length>0) {Label(new Rect(name.x,y,w,21),detail,Dim,GameFont.Tiny);y+=21;}
            if(IconBook.Has(e)){
                if(IconBook.Strip(e,name.x,y,false) && !e.MultipleLinks) Close();
                y+=25;
            }
            ClockText.Draw(e,name.x,y,w,false);
            if(Mouse.IsOver(name)) Tip(name,ClockText.Summary(e));
            if(Hit(name)) Edit(b,e);
            float end=r.width-34;
            if(Tool(new Rect(end,r.center.y-16,32,32),"More",T("Actions"),Dim)) RowMenu(row);
            end-=29;
            if(Tool(new Rect(end,r.center.y-16,28,32),"Pin",T(e.pinned?"UnpinTask":"PinTask"),e.pinned?Gold:Line,17))
                b.PinTask(e,book);
            if(manual)
            {
                end-=31;
                for(int step=-1;step<=1;step+=2)
                {
                    int j=i+step;
                    if(j<0 || j>=rows.Count || rows[j].task.done!=done)continue;
                    if(Tool(new Rect(end,r.center.y+(step<0?-22:0),27,22),step<0?"Up":"Down",T(step<0?"Up":"Down"),Dim,14))
                    {
                        var items=b.tasks;
                        int index=items.IndexOf(rows[j].task);
                        items.Remove(e);items.Insert(index,e);book.Changed();
                    }
                }
            }
            if(e.Linked)
            {
                end-=32;
                if(Locate(new Rect(end,r.center.y-16,31,32),e) && !e.MultipleLinks) Close();
            }
        }
    }
}
