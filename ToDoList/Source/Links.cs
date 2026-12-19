using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using RimWorld.Planet;

namespace ToDoList.Planner
{
    public sealed class TaskLocation : IExposable
    {
        public Thing target;
        public int mapId=-1;
        public IntVec3 cell=IntVec3.Invalid;
        public string place="";
        public TaskLocation(){}
        internal TaskLocation(Thing value){ target=value;Refresh(); }
        internal TaskLocation Copy() => (TaskLocation)MemberwiseClone();
        internal void Refresh()
        {
            if(target==null || target.Destroyed || target.MapHeld==null)return;
            mapId=target.MapHeld.uniqueID;
            cell=target.PositionHeld;
            place=target.LabelShort;
        }
        internal static GlobalTargetInfo Resolve(Thing thing,int mapId,IntVec3 cell)
        {
            if(thing!=null && !thing.Destroyed && thing.MapHeld!=null)return new GlobalTargetInfo(thing);
            var map=mapId<0?null:Find.Maps.FirstOrDefault(m=>m.uniqueID==mapId);
            return map!=null && cell.IsValid && cell.InBounds(map)?new GlobalTargetInfo(cell,map):GlobalTargetInfo.Invalid;
        }
        public void ExposeData()
        {
            if(Scribe.mode==LoadSaveMode.Saving){Refresh();if(target?.Destroyed==true)target=null;}
            Scribe_References.Look(ref target,"thing");
            Scribe_Values.Look(ref mapId,"mapId",-1);
            Scribe_Values.Look(ref cell,"cell",IntVec3.Invalid);
            Scribe_Values.Look(ref place,"place","");
        }
    }
    public sealed partial class Entry
    {
        public List<TaskLocation> others;
        public bool pinned;
        internal bool Primary => target!=null || mapId>=0;
        public bool Linked => Primary || (others?.Count??0)>0;
        private string First => Primary ? place : others!=null && others.Count>0 ? others[0].place : "";
        public string LinkLabel
        {
            get {
                int n=(others?.Count??0)+(Primary?1:0);
                string first=Words.Plain(First);
                return n<2?first:first+Words.With(n==2?"OneOther":"Others",(n-1).ToString());
            }
        }
        internal string LinkDetails() => string.Join("\n",new[]{Primary?Words.Plain(place):null}
            .Concat(others?.Select(o=>Words.Plain(o.place))??Enumerable.Empty<string>()).Where(x=>!string.IsNullOrEmpty(x)));
        internal bool AddSelected(IEnumerable<object> selected)
        {
            if(selected==null) return false;
            bool found=false;
            var known=new HashSet<Thing>();
            if(target!=null)known.Add(target);
            if(others!=null) foreach(var item in others)if(item.target!=null)known.Add(item.target);
            foreach(var obj in selected){
                if(!(obj is Thing t) || !t.Spawned || !(t is Pawn || t is Building || t.def?.category==ThingCategory.Item))continue;
                found=true;
                if(!known.Add(t))continue;
                if(!Linked) Link(t);
                else (others??(others=new List<TaskLocation>())).Add(new TaskLocation(t));
            }
            return found;
        }
        public void Link(Thing thing)
        {
            nextLink=0;
            others=null;
            target=thing;
            cell=thing?.PositionHeld??IntVec3.Invalid;
            mapId=thing?.MapHeld?.uniqueID??-1;
            place=thing?.LabelShort??"";
        }
        public void RefreshLocation()
        {
            if(target!=null && !target.Destroyed && target.MapHeld!=null){
                mapId=target.MapHeld.uniqueID;
                cell=target.PositionHeld;
                place=target.LabelShort;
            }
            if(others!=null) foreach(var o in others)o.Refresh();
        }
        internal IEnumerable<GlobalTargetInfo> Locations()
        {
            if(Primary){
                var dest=TaskLocation.Resolve(target,mapId,cell);
                if(dest.IsValid)yield return dest;
            }
            if(others!=null)foreach(var o in others){
                var dest=TaskLocation.Resolve(o.target,o.mapId,o.cell);
                if(dest.IsValid)yield return dest;
            }
        }
        public GlobalTargetInfo Destination()
        {
            foreach(var location in Locations()) return location;
            return GlobalTargetInfo.Invalid;
        }
        // Per-session navigation state. Saving or previewing a tooltip never advances it.
        private int nextLink;
        private int LinkCount => (Primary?1:0)+(others?.Count??0);
        internal bool MultipleLinks => LinkCount>1;
        private GlobalTargetInfo NextLocation(out int index)
        {
            int count=LinkCount;
            for(int offset=0;offset<count;offset++)
            {
                int slot=(nextLink+offset)%count;
                GlobalTargetInfo dest;
                if(Primary && slot==0)
                    dest=TaskLocation.Resolve(target,mapId,cell);
                else
                {
                    var location=others[slot-(Primary?1:0)];
                    if(location==null)continue;
                    dest=TaskLocation.Resolve(location.target,location.mapId,location.cell);
                }
                if(!dest.IsValid || !CameraJumper.CanJump(dest))continue;
                index=slot;
                return dest;
            }
            index=-1;
            return GlobalTargetInfo.Invalid;
        }
        internal string JumpTip()
        {
            if(!MultipleLinks)return Words.With("Jump",LinkLabel);
            var dest=NextLocation(out int index);
            if(index<0)return Words.T("Unavailable");
            string name=dest.HasThing ? dest.Thing.LabelShort :
                Primary && index==0 ? place : others[index-(Primary?1:0)].place;
            if(string.IsNullOrWhiteSpace(name)) name=dest.Cell.ToString();
            return Words.With("JumpNext",Words.Plain(name)+" ("+(index+1)+"/"+LinkCount+")");
        }
        public bool Jump()
        {
            var dest=NextLocation(out int index);
            if(index<0){
                Messages.Message(Words.T("Unavailable"),MessageTypeDefOf.RejectInput,false);
                return false;
            }
            if(dest.HasThing)CameraJumper.TryJumpAndSelect(dest);
            else CameraJumper.TryJump(dest);
            nextLink=(index+1)%LinkCount;
            return true;
        }
    }
}
