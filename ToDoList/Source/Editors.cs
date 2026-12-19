using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Ink;
using static ToDoList.Planner.Words;

namespace ToDoList.Planner
{
    internal sealed class ListSheet : Sheet
    {
        private readonly Journal journal;
        private readonly Board original;
        private readonly Action<Board> saved;
        private string name;
        private int color;
        public ListSheet(Journal j,Board b,Action<Board> callback)
        {
            journal=j;original=b;saved=callback;name=b?.Label ?? "";
            color=b==null ? j.boards.Count%Swatches.Length : b.color;
        }
        public override Vector2 InitialSize => new Vector2(410,240);
        private void Save()
        {
            string label=Trim(name,42);
            if(label.Length==0) {Reject("NeedList");return;}
            if(journal.boards.Any(v=>v!=original && string.Equals(v.Label,Plain(label),StringComparison.OrdinalIgnoreCase)))
            {Reject("Duplicate");return;}
            var b=original ?? new Board();
            b.name=label;b.color=color;
            if(original==null) journal.boards.Add(b);
            saved(b);Close();
        }
        public override void DoWindowContents(Rect r)
        {
            Header(r,T(original==null?"NewList":"EditList"));
            bool submit=Enter("ToDoList_Name");
            name=Field(new Rect(20,74,r.width-40,34),"ToDoList_Name",name,T("ListName"),42);
            for(int i=0;i<Swatches.Length;i++)
            {
                var c=new Rect(20+i*44,128,35,32);
                Box(c,Swatches[i]);
                if(color==i) Icon(new Rect(c.x+7,c.y+5,21,21),"Check",Dark);
                if(Hit(c))color=i;
            }
            if(submit) Save();
            Footer(r,Save);
        }
    }

    internal sealed class PasteSheet : Sheet
    {
        private readonly Board board;
        private readonly Action added;
        private string lines="";
        private Vector2 scroll;
        public PasteSheet(Board b,Action add) {board=b;added=add;forcePause=PlannerSettings.Pause;}
        public override Vector2 InitialSize => new Vector2(Math.Min(UI.screenWidth-20,550),Math.Min(435,UI.screenHeight-28));
        private void Add()
        {
            if(board.AddLines(lines)==0) {Reject("NeedTask");return;}
            added();Close();
        }
        internal static string Area(Rect r,string value,ref Vector2 scroll,int max)
        {
            float width=r.width-18;
            float h=Math.Max(r.height,Height(Plain(value)+"\n ",width-22)+24);
            var inside=new Rect(0,0,width,h);
            Widgets.BeginScrollView(r,ref scroll,inside);
            string next=Widgets.TextArea(inside,value);
            Widgets.EndScrollView();
            return next.Length<=max ? next : next.Substring(0,char.IsHighSurrogate(next[max-1])?max-1:max);
        }
        public override void DoWindowContents(Rect r)
        {
            Header(r,T("Paste"));
            Label(new Rect(20,65,r.width-40,36),With("PasteHint",board.Label),Dim);
            lines=Area(new Rect(20,108,r.width-40,r.height-175),lines,ref scroll,12000);
            Label(new Rect(20,r.height-53,180,35),With("Count",lines.Split('\n').Count(v=>!string.IsNullOrWhiteSpace(v)).ToString()),Dim);
            Footer(r,Add,"Add");
        }
    }

    internal sealed class TaskSheet : Sheet
    {
        private readonly Journal journal;
        private readonly Entry original, draft;
        private readonly Board from;
        private Board to;
        private readonly Action<Board> saved;
        private int hours=-1, limit=-1;
        private Vector2 bodyScroll;
        private bool repeat;
        private Vector2 scroll;
        private static readonly int[] Times={1,3,6,12,18,24,36,48,72,120,168,360,720,1440};
        public TaskSheet(Journal book, Board board, Entry entry, string title, Action<Board> callback)
        {
            forcePause=entry==null && PlannerSettings.Pause;
            journal=book;from=to=board;original=entry;saved=callback;
            draft=entry?.Copy() ?? new Entry{title=title};
            repeat=draft.interval>0;
        }
        public override Vector2 InitialSize => new Vector2(Math.Min(636,UI.screenWidth-24),Math.Min(IconBook.On ? 654 : 610,UI.screenHeight-26));
        private void Save()
        {
            draft.title=Title(draft.title);draft.notes=Trim(draft.notes,3000);
            if(draft.title.Length==0) {Reject("NeedTask");return;}
            if(original==null) draft.created=Journal.Now;
            if(limit>=0) draft.SetLimit(Journal.Now,limit);
            if(hours>=0) draft.Schedule(Journal.Now,hours,repeat);
            else if(original!=null)
            {
                draft.due=original.due;draft.alerted=original.alerted;draft.interval=original.interval;
            }
            journal.Put(from,original,to,draft);
            saved(to);Close();
        }
        private void TimeMenu(bool expiry)
        {
            var opts=new List<FloatMenuOption>{new FloatMenuOption(T(expiry?"NoLimit":"Off"),()=>{
                if(expiry)limit=0;
                else { hours=0;repeat=false; }
            })};
            if(original!=null && (expiry ? original.deadline : original.due)>=0)
                opts.Add(new FloatMenuOption(T("Keep"),()=>{
                    if(expiry)limit=-1;
                    else {hours=-1;repeat=original.interval>0;}
                }));
            foreach(int h in Times) opts.Add(new FloatMenuOption(Span(h),()=>{if(expiry)limit=h;else hours=h;}));
            Menu(opts);
        }
        private string CurrentTime(bool expiry)
        {
            int requested=expiry?limit:hours;
            if(requested>0) return Span(requested);
            int value=expiry?draft.deadline:draft.due;
            if(requested==0 || value<0) return T(expiry?"NoLimit":"Off");
            if(draft.done) return T("Keep");
            var live=original??draft;
            return expiry?ClockText.Limit(live,Journal.Now):ClockText.Reminder(live,Journal.Now);
        }
        private void Choices(float w)
        {
            float split=(float)Math.Floor(w*.55f);
            Label(new Rect(0,48,104,34),T("CurrentList"),Pale);
            if(Button(new Rect(106,48,split-116,34),to.Label,false,"List"))
                Menu(journal.boards.Select(b=>new FloatMenuOption(b.Label,()=>to=b)).ToList());
            Label(new Rect(split,48,74,34),T("PriorityLabel"),Pale);
            if(Button(new Rect(split+75,48,w-split-75,34),PriorityName(draft.priority),false,"Flag"))
                Menu(Enumerable.Range(0,3).Select(p=>new FloatMenuOption(PriorityName(p),()=>draft.priority=p)).ToList());
            Box(new Rect(w-5,49,4,32),Priority(draft.priority));
        }
        private FloatMenuOption Delivery(int i)
        {
            return new FloatMenuOption(ClockText.Channel(i),()=>draft.channel=i,extraPartWidth:48,extraPartOnGUI:r=>{
                ChannelIcon(new Rect(r.center.x-(i==2?20:9),r.center.y-9,18,18),ClockText.Symbol(i),Pale);
                return false;
            });
        }
        private void Form(float w,float h,ref bool submit)
        {
            submit=Enter("ToDoList_TaskTitle");
            draft.title=Field(new Rect(0,0,w,36),"ToDoList_TaskTitle",draft.title,T("TaskTitle"),180);
            Choices(w);
            float top=88;
            if(IconBook.On)
            {
                var addIcons=new Rect(0,top+4,158,33);
                Tip(addIcons,T("IconCost"));
                if(Button(addIcons,T("AddIcon"),false,"Plus"))
                    Find.WindowStack.Add(new IconPicker(draft));
                IconBook.Strip(draft,169,top+4,true);
                top+=44;
            }
            Label(new Rect(0,top,w,27),T("Notes"),Dim);
            float y=h-237;
            draft.notes=PasteSheet.Area(new Rect(0,top+29,w,y-top-40),draft.notes,ref scroll,3000);
            Label(new Rect(0,y,132,34),T("Limit"),Pale);
            if(Button(new Rect(134,y,w-134,34),CurrentTime(true),false,"Clock")) TimeMenu(true);
            y+=40;
            Label(new Rect(0,y,132,34),T("Alarm"),Pale);
            if(Button(new Rect(134,y,w-272,34),CurrentTime(false),false,ClockText.Symbol(draft.channel))) TimeMenu(false);
            if(Button(new Rect(w-130,y,130,34),T(repeat?"Repeat":"Once"),false,"Repeat",repeat))
            {
                if(hours<0) hours=draft.interval>0 ? draft.interval/2500 : draft.due>Journal.Now ? Math.Max(1,(draft.due-Journal.Now+2499)/2500) : 24;
                if(hours==0)hours=24;
                repeat=!repeat;
            }
            y+=40;
            Label(new Rect(0,y,132,34),T("Delivery"),Pale);
            if(Button(new Rect(134,y,w-134,34),ClockText.Channel(draft.channel),false,ClockText.Symbol(draft.channel)))
                Menu(Enumerable.Range(0,3).Select(i=>Delivery(i)).ToList());
            string info=repeat ? With("Every",Span(hours<0?draft.interval/2500:hours)) : T("AlarmHint");
            Label(new Rect(0,y+36,w,24),info,Dim,GameFont.Tiny);
            y+=70;
            var selection=Find.CurrentMap==null ? null : Find.Selector?.SelectedObjectsListForReading;
            if(Button(new Rect(0,y,174,33),T("Link"),false,"Locate",draft.Linked))
            {
                if(!draft.AddSelected(selection)) Reject("Pick");
            }
            var linkedRect=new Rect(184,y,w-220,33);
            Label(linkedRect,draft.Linked ? draft.LinkLabel : T("NoLink"),Pale);
            if(draft.Linked && Mouse.IsOver(linkedRect)) Tip(linkedRect,draft.LinkDetails());
            if(draft.Linked && Tool(new Rect(w-31,y,30,32),"Close",T("Unlink"),Dim,15)) draft.Link(null);
            Label(new Rect(0,y+36,w,25),T("LinkHelp"),Dim,GameFont.Tiny);
        }
        public override void DoWindowContents(Rect r)
        {
            Header(r,T(original==null?"NewTask":"Edit"));
            var outer=new Rect(20,70,r.width-40,r.height-136);
            float height=Math.Max(outer.height,IconBook.On?472:428);
            var inner=new Rect(0,0,outer.width-(height>outer.height?18:0),height);
            bool submit=false;
            Widgets.BeginScrollView(outer,ref bodyScroll,inner);
            Form(inner.width,inner.height,ref submit);
            Widgets.EndScrollView();
            if(original!=null && Tool(new Rect(20,r.height-52,36,34),"Trash",T("DeleteTask"),Red))
                Confirm(With("ConfirmTask",Plain(original.title)),()=>{from.tasks.Remove(original);journal.Changed();Close();});
            if(submit) Save();
            Footer(r,Save);
        }
    }
}
