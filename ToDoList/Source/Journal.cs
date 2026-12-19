using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

[assembly: AssemblyVersion("1.1.1.0")]
namespace ToDoList.Planner
{
    internal static class Words
    {
        public static string T(string id) => ("ToDoList_" + id).Translate().ToString();
        public static string With(string id, string value) => ("ToDoList_" + id).Translate(value.Named("VALUE")).ToString();
        public static string Plain(string s) => (s ?? "").Replace('<','‹').Replace('>','›');
        public static string Trim(string value, int max)
        {
            var s = (value ?? "").Trim();
            if (s.Length <= max) return s;
            return s.Substring(0, char.IsHighSurrogate(s[max-1]) ? max-1 : max);
        }
        public static string Title(string s) => Trim((s ?? "").Replace('\n',' ').Replace('\r',' '),180);
    }

    public sealed partial class Entry : IExposable
    {
        public string title="", notes="";
        public int priority;
        public bool done;
        public int due=-1, interval, deadline=-1, created=-1, finished=-1, channel;
        public List<string> icons;
        public int Clock => done && finished>=0 ? finished : Journal.Now;
        public bool Timed => deadline>=0 || due>=0;
        public int SortTime => deadline<0 ? due<0 ? int.MaxValue : due : due<0 ? deadline : Math.Min(deadline,due);
        public void SetLimit(int now,int hours) {deadline=hours>0 ? now+Math.Min(hours,1440)*2500 : -1;}
        public bool alerted;
        public Thing target;
        public int mapId=-1;
        public IntVec3 cell=IntVec3.Invalid;
        public string place="";
        private string measuredTitle;
        private float measuredWidth, measuredHeight;
        internal float MeasureTitle(float width)
        {
            if(measuredTitle!=title || width!=measuredWidth)
            {
                measuredTitle=title;measuredWidth=width;
                measuredHeight=Ink.Height(Words.Plain(title),width);
            }
            return measuredHeight;
        }

        public void Schedule(int now, int hours, bool repeat)
        {
            int ticks=Math.Max(0,Math.Min(1440,hours))*2500;
            due=ticks==0 ? -1 : now+ticks;
            interval=repeat ? ticks : 0;
            alerted=false;
        }
        public bool CheckAlarm(int now)
        {
            if (done || due<0 || now<due || (alerted && interval<=0)) return false;
            alerted=true;
            if (interval>0) due+=((now-due)/interval+1)*interval;
            return true;
        }
        public void Toggle(int now)
        {
            done=!done;finished=done ? now : -1;
            if (!done && interval>0) { due=now+interval; alerted=false; }
        }
        public Entry Copy()
        {
            var copy=(Entry)MemberwiseClone();
            if(others!=null)copy.others=others.Select(x=>x.Copy()).ToList();
            if(icons!=null) copy.icons=new List<string>(icons);
            return copy;
        }
        public void ExposeData()
        {
            if (Scribe.mode==LoadSaveMode.Saving)
            {
                RefreshLocation();
                if (target != null && target.Destroyed) target=null;
            }
            Scribe_Values.Look(ref title,"title","");
            Scribe_Values.Look(ref notes,"notes","");
            Scribe_Values.Look(ref priority,"priority");
            Scribe_Values.Look(ref done,"done");
            Scribe_Values.Look(ref due,"due",-1);
            Scribe_Values.Look(ref created,"created",-1);
            Scribe_Values.Look(ref deadline,"deadline",-1);
            Scribe_Values.Look(ref finished,"finished",-1);
            Scribe_Values.Look(ref channel,"channel");
            if(icons!=null || Scribe.mode!=LoadSaveMode.Saving)
                Scribe_Collections.Look(ref icons,"icons",LookMode.Value);
            Scribe_Values.Look(ref interval,"interval");
            Scribe_Values.Look(ref alerted,"alerted");
            Scribe_References.Look(ref target,"target");
            Scribe_Values.Look(ref pinned,"pinned");
            if(others!=null || Scribe.mode!=LoadSaveMode.Saving) Scribe_Collections.Look(ref others,"moreTargets",LookMode.Deep);
            Scribe_Values.Look(ref cell,"cell",IntVec3.Invalid);
            Scribe_Values.Look(ref mapId,"mapId",-1);
            Scribe_Values.Look(ref place,"place","");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                title=title ?? ""; notes=(notes ?? "").Replace("\r\n","\n").Replace('\r','\n'); place=place ?? "";
                priority=Math.Max(0,Math.Min(2,priority));
                if (interval<0) interval=0;
                if(channel<0 || channel>2) channel=0;
                others?.RemoveAll(o=>o==null || (o.target==null && o.mapId<0));
                icons?.RemoveAll(string.IsNullOrWhiteSpace);
            }
        }
    }

    public sealed class Board : IExposable
    {
        public string name="";
        public int color;
        public bool pinned;
        public List<Entry> tasks=new List<Entry>();
        public string Label => string.IsNullOrEmpty(name) ? Words.T("Inbox") : Words.Plain(name);
        internal bool Partial => tasks.Exists(t=>t.pinned);
        internal int Hidden => Partial?tasks.Count(t=>!t.done && !t.pinned):0;
        internal void PinTask(Entry e, Journal book)
        {
            e.pinned=!e.pinned;
            if(e.pinned){pinned=true;book.showPins=true;book.folded=false;}
            book.Changed();
        }
        internal bool NoOpenTasks => !tasks.Exists(task=>!task.done);
        public int Active
        {
            get {int count=0;foreach(var t in tasks) if(!t.done)count++;return count;}
        }
        public int AddLines(string text)
        {
            int start=tasks.Count, now=Journal.Now;
            foreach(var line in (text ?? "").Split('\n'))
            {
                string title=Words.Title(line);
                if (title.Length>0) tasks.Add(new Entry{title=title,created=now});
            }
            return tasks.Count-start;
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref name,"name","");
            Scribe_Values.Look(ref color,"color");
            Scribe_Values.Look(ref pinned,"pinned");
            Scribe_Collections.Look(ref tasks,"tasks",LookMode.Deep);
            if (Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                if (tasks==null) tasks=new List<Entry>();
                tasks.RemoveAll(x=>x==null);
                color=Math.Max(0,Math.Min(5,color));
            }
        }
    }

    internal sealed class Row
    {
        public Board board;
        public Entry task;
        public Row(Board b, Entry e) {board=b;task=e;}
    }

    public sealed class Journal : GameComponent
    {
        public List<Board> boards=new List<Board>{new Board()};
        public bool showPins=true, folded;
        public float x=-1, y=-1;
        private const int DefaultWidth=317, DefaultHeight=324;
        public int panelWidth=DefaultWidth, panelHeight=DefaultHeight;
        public int selected;
        internal int revision;
        private int nextAlarm;
        internal void Changed() {revision++;nextAlarm=0;}
        public static Journal CurrentBook => Current.Game?.GetComponent<Journal>();
        public static int Now => Find.TickManager.TicksGame;
        public Journal(Game game) {}
        internal List<string> checkedIcons;
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            IconBook.Clear();
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref boards,"lists",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.Saving) IconBook.Flush(this);
            if(checkedIcons!=null || Scribe.mode!=LoadSaveMode.Saving)
                Scribe_Collections.Look(ref checkedIcons,"iconIndex",LookMode.Value);
            Scribe_Values.Look(ref showPins,"showPins",true);
            Scribe_Values.Look(ref folded,"collapsed");
            Scribe_Values.Look(ref x,"pinX",-1);
            Scribe_Values.Look(ref y,"pinY",-1);
            // Old saves stored the small, medium or large preset instead of dimensions.
            int legacySize=1;
            if(Scribe.mode==LoadSaveMode.LoadingVars)
                Scribe_Values.Look(ref legacySize,"panelSize",1);
            int step=Math.Max(0,Math.Min(2,legacySize))-1;
            Scribe_Values.Look(ref panelWidth,"pinWidth",DefaultWidth+step*51);
            Scribe_Values.Look(ref panelHeight,"pinHeight",DefaultHeight+step*102);
            Scribe_Values.Look(ref selected,"selected");
            if (Scribe.mode==LoadSaveMode.PostLoadInit || boards==null)
            {
                if(boards==null) boards=new List<Board>();
                boards.RemoveAll(b=>b==null);
                if(boards.Count==0) boards.Add(new Board());
                selected=Math.Max(0,Math.Min(boards.Count-1,selected));
            }
        }
        public static void Shift<T>(List<T> list,T item,int step)
        {
            int old=list.IndexOf(item), pos=old+step;
            if(old<0 || pos<0 || pos>=list.Count) return;
            list.RemoveAt(old);list.Insert(pos,item);
        }
        public void Put(Board origin,Entry item,Board dest,Entry value)
        {
            Changed();
            int slot=origin==null || item==null ? -1 : origin.tasks.IndexOf(item);
            if(slot>=0 && origin==dest) dest.tasks[slot]=value;
            else {
                if(slot>=0) origin.tasks.RemoveAt(slot);
                dest.tasks.Add(value);
                if(value.pinned)dest.pinned=true;
            }
        }
        internal List<Row> Rows(Board board,int scope,int filter,int order,string query)
        {
            var rows=new List<Row>();
            string q=(query ?? "").Trim(), key=PlannerSearch.Normalize(q);
            foreach(var b in boards)
            {
                if (board!=null && board!=b) continue;
                bool matchList=q.Length>0 && PlannerSearch.Found(b.Label,q,key);
                foreach(var e in b.tasks)
                {
                    if (scope==1 && e.priority==0 || scope==2 && !e.Timed) continue;
                    if (filter==0 && e.done || filter==1 && !e.done) continue;
                    if (q.Length>0 && !matchList && !PlannerSearch.Found(e.title,q,key) &&
                        !PlannerSearch.Found(e.notes,q,key) &&
                        (!e.Linked || !PlannerSearch.Found(e.LinkDetails(),q,key))) continue;
                    rows.Add(new Row(b,e));
                }
            }
            var sorted=rows.OrderBy(r=>r.task.done);
            if (order==1) sorted=sorted.ThenByDescending(r=>r.task.priority);
            if (order==2) sorted=sorted.ThenBy(r=>r.task.SortTime);
            return sorted.ToList();
        }
        public override void GameComponentTick()
        {
            int now=Now;
            if(now<nextAlarm) return;
            nextAlarm=int.MaxValue;
            foreach(var b in boards)
                foreach(var e in b.tasks)
                {
                    if(e.done || e.due<0 || (e.alerted && e.interval<=0))continue;
                    if(e.CheckAlarm(now))
                    {
                        revision++;
                        string msg=Words.With("Alert",b.Label+" · "+Words.Plain(e.title));
                        var destinations=e.Locations().ToArray();
                        var look=destinations.Length==0 ? LookTargets.Invalid : new LookTargets(destinations);
                        if(e.channel!=1)
                        {
                            if(destinations.Length!=0) Messages.Message(msg,look,MessageTypeDefOf.NeutralEvent,true);
                            else Messages.Message(msg,MessageTypeDefOf.NeutralEvent,true);
                        }
                        if(e.channel!=0)
                        {
                            string body=msg;
                            if(!string.IsNullOrEmpty(e.notes)) body+="\n\n"+Words.Plain(e.notes);
                            if(e.deadline>=0) body+="\n\n"+ClockText.Limit(e,now);
                            Find.LetterStack.ReceiveLetter(Words.With("LetterTitle",Words.Plain(e.title)),body,LetterDefOf.NeutralEvent,
                                look);
                        }
                    }
                    if(!e.alerted || e.interval>0) nextAlarm=Math.Min(nextAlarm,e.due);
                }
        }
        public void TogglePanel()
        {
            if(!boards.Any(b=>b.pinned))
            {
                boards[Math.Min(selected,boards.Count-1)].pinned=true;
                showPins=true; folded=false;
            }
            else showPins=!showPins;
        }
        public override void GameComponentUpdate()
        {
            var stack=Find.WindowStack;
            if(stack==null || Current.ProgramState!=ProgramState.Playing) return;
            if(IconBook.On) IconBook.Get(this).Advance();
            bool show=showPins && boards.Exists(b=>b.pinned);
            var panel=stack.WindowOfType<PinPanel>();
            if (panel!=null && (!show || panel.book!=this)) {stack.TryRemove(panel,false);panel=null;}
            if (show && panel==null) stack.Add(new PinPanel(this));
        }
    }

    public sealed class ChecklistButton : MainButtonWorker
    {
        public override void Activate()
        {
            var book=Journal.CurrentBook;
            if (book==null) return;
            if (!Find.WindowStack.TryRemove(typeof(Planner))) Find.WindowStack.Add(new Planner(book));
        }
        public override void DoButton(Rect rect)
        {
            var ev=Event.current;
            if (ev.type==EventType.MouseDown && ev.button==1 && Mouse.IsOver(rect) && !Disabled)
            {
                Journal.CurrentBook?.TogglePanel();
                ev.Use();
                return;
            }
            base.DoButton(rect);
        }
    }
}
