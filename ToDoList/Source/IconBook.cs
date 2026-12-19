using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Ink;
using static ToDoList.Planner.Words;

namespace ToDoList.Planner
{
    public sealed class PlannerSettings : ModSettings
    {
        public bool itemIcons=true;
        public bool pauseOnCreate=true;
        internal static bool Pause => PlannerMod.settings?.pauseOnCreate??true;
        public int transparency=25;
        public override void ExposeData() {Scribe_Values.Look(ref itemIcons,"itemIcons",true);
            Scribe_Values.Look(ref pauseOnCreate,"pauseOnCreate",true);
            Scribe_Values.Look(ref transparency,"transparency",25);
            transparency=Math.Max(0,Math.Min(100,transparency));}
    }
    public sealed class PlannerMod : Mod
    {
        internal static PlannerSettings settings;
        public PlannerMod(ModContentPack pack) : base(pack)
        {
            instance=this;
            settings=GetSettings<PlannerSettings>();
            LongEventHandler.ExecuteWhenFinished(()=>Listing.Initialize(pack));
        }
        internal static PlannerMod instance;
        public static void OpenSettings()
        {
            if(instance!=null)Find.WindowStack.Add(new RimWorld.Dialog_ModSettings(instance));
        }
        public override string SettingsCategory() => PlannerSearch.OurTitle(Listing.Category(Content));
        public override void DoSettingsWindowContents(Rect r)
        {
            float w=Math.Min(620,r.width);
            var rect=new Rect(r.x,r.y,w,38);
            Widgets.CheckboxLabeled(rect,T("UseIcons"),ref settings.itemIcons);
            Tip(rect,T("IconCost"));
            if(!settings.itemIcons)IconBook.Clear();
            Label(new Rect(r.x,r.y+52,w,29),With("Transparency",settings.transparency.ToString()),Pale);
            settings.transparency=(int)Widgets.HorizontalSlider(new Rect(r.x,r.y+87,w,30),settings.transparency,0,100,true,null,"0%","100%",1f);
            Widgets.CheckboxLabeled(new Rect(r.x,r.y+122,w,35),T("PauseCreate"),ref settings.pauseOnCreate);
            if(!settings.itemIcons)return;
            var current=Current.ProgramState==ProgramState.Playing?Journal.CurrentBook:null;
            string status=current==null?T("LoadFirst"):IconBook.Get(current).Status;
            Label(new Rect(r.x,r.y+167,w,35),status,Dim);
            Label(new Rect(r.x,r.y+209,w,72),T("IconCost"),Dim,GameFont.Small,TextAnchor.UpperLeft,true);
            if(current!=null && Button(new Rect(r.x,r.y+292,225,36),T("Reindex"))){
                IconBook.Clear();
                current.checkedIcons=null;
            }
        }
    }
    internal static class IconBook
    {
        internal static bool On => PlannerMod.settings?.itemIcons==true;
        private static Catalog index;
        internal static Catalog Get(Journal current=null)
        {
            if(!On)return null;
            current=current??Journal.CurrentBook;
            if(index!=null && index.owner!=current)Clear();
            return index??(index=new Catalog(current));
        }
        internal static void Flush(Journal journal)
        {
            if(index!=null && index.owner==journal && index.Done)journal.checkedIcons=index.Snapshot();
        }
        internal static void Clear()
        {
            if(index==null)return;
            var journal=index.owner;
            if(journal!=null)Flush(journal);
            index.Stop();
            index=null;
        }
        internal static bool RightClick(Rect r)
        {
            if(!Mouse.IsOver(r))return false;
            var ev=Event.current;
            if(ev==null || ev.type!=EventType.MouseDown || ev.button!=1)return false;
            ev.Use();return true;
        }

        internal static bool Has(Entry e) => On && e.icons!=null && e.icons.Count>0;
        internal static int Extra(Entry e) => Has(e)?25:0;
        internal static bool Valid(Texture2D tex)
        {
            return tex!=null && tex!=BaseContent.BadTex && tex!=BaseContent.PlaceholderImage && tex!=BaseContent.ClearTex && tex!=BaseContent.WhiteTex &&
                   tex!=BaseContent.BlackTex && tex!=BaseContent.GreyTex && tex!=BaseContent.YellowTex &&
                   tex.width>=8 && tex.height>=8;
        }
        internal static bool HasDetail(Texture2D tex)
        {
            int n=0,delta=0;
            Color first=default;
            int w=tex.width,h=tex.height;
            for(int grid=16;grid<=32;grid*=2)
            {
                for(int y=0;y<grid;y++) for(int x=0;x<grid;x++)
                {
                    var c=tex.GetPixel(((x*2+1)*w)/(2*grid),((y*2+1)*h)/(2*grid));
                    if(c.a<.64f) continue;
                    if(n++==0) first=c;
                    else if(Math.Abs(c.r-first.r)+Math.Abs(c.g-first.g)+Math.Abs(c.b-first.b)>.095f) delta++;
                    if(n>=5 && delta>=2) return true;
                }
                if(n>28 && delta==0) return false;
            }
            return false;
        }
        internal static void Draw(Rect r,ThingDef def,Texture2D texture=null)
        {
            if(def.defName==PlannerSearch.ListIcon){Icon(r,"Checklist",Pale);return;}
            var color=GUI.color;
            GUI.color=def.uiIconColor.a>0 ? def.uiIconColor : Color.white;
            Widgets.DrawTextureFitted(r,texture??def.uiIcon,1f);
            GUI.color=color;
        }
        internal static bool Strip(Entry e,float x,float y,bool edit)
        {
            if(!Has(e)) return false;
            bool jumped=false;
            float size=edit?32:22;
            for(int i=0;i<e.icons.Count;i++)
            {
                string id=e.icons[i];
                bool special=id==PlannerSearch.ListIcon;
                bool portrait=id.StartsWith(Catalog.Prefix,StringComparison.Ordinal);
                var def=special || portrait?null:DefDatabase<ThingDef>.GetNamedSilentFail(e.icons[i]);
                var r=new Rect(x+i*(size+4),y,size,size);
                string label=null;
                if(portrait)label=Get().Portrait(r,id);
                else if(special)Icon(r,"Checklist",Pale);
                else if(def?.category==ThingCategory.Pawn)Get().DrawRace(r,def);
                else if(def!=null && Valid(def.uiIcon)) Draw(r,def);
                else if(edit) Icon(r,"Close",Dim);
                if(Mouse.IsOver(r))
                {
                    string name=special?T("Title"):label??def?.label??e.icons[i];
                    Tip(r,edit?With("RemoveIcon",name):e.Linked?name+"\n"+e.JumpTip():name);
                }
                if(edit && (RightClick(r) || Hit(r))) {e.icons.RemoveAt(i);break;}
                if(!edit && e.Linked && Hit(r)) jumped=e.Jump();
            }
            return jumped;
        }
    }
    internal sealed class ItemGroup
    {
        internal readonly string label;
        internal readonly List<ThingDef> items=new List<ThingDef>();
        internal readonly List<ItemGroup> children=new List<ItemGroup>();
        internal readonly ItemGroup parent;
        internal bool expanded;
        internal int invalid;
        internal ItemGroup(string label,ItemGroup parent=null)
        {
            this.label=label;this.parent=parent;
            if(parent!=null) parent.children.Add(this);
        }
        internal ItemGroup Child(string name)
        {
            foreach(var c in children) if(c.label==name)return c;
            return new ItemGroup(name,this);
        }
        internal void Add(ThingDef def)
        {
            for(ItemGroup g=this;g!=null;g=g.parent) g.items.Add(def);
        }
        internal void Sort()
        {
            children.Sort((a,b)=>string.Compare(a.label,b.label,StringComparison.CurrentCulture));
            foreach(var child in children) child.Sort();
        }
    }
    internal sealed class Catalog
    {
        internal readonly ItemGroup root=new ItemGroup(T("AllIcons"));
        internal string Status=>Done?With("IconCount",Count.ToString()):With("Indexing",Percent.ToString());
        private readonly Dictionary<ThingCategoryDef,ItemGroup> groups=new Dictionary<ThingCategoryDef,ItemGroup>();
        private readonly List<ThingDef> defs=DefDatabase<ThingDef>.AllDefsListForReading;
        private int at;
        internal bool Done=>at>=defs.Count;
        internal int Percent=>at*100/Math.Max(1,defs.Count);
        
        private ItemGroup Category(ThingCategoryDef cat,int depth)
        {
            if(depth>=12 || cat==null || cat.defName=="Root") return root;
            if(groups.TryGetValue(cat,out var group)) return group;
            group=Category(cat.parent,depth+1);
            if(!string.IsNullOrWhiteSpace(cat.label)) group=group.Child(cat.LabelCap.ToString());
            groups[cat]=group;
            return group;
        }
        internal ItemGroup Group(ThingDef def)
        {
            if(def.category==ThingCategory.Building)
            {
                var b=root.Child(T("Buildings"));
                var menu=def.designationCategory;
                return string.IsNullOrWhiteSpace(menu?.label)?b:b.Child(menu.LabelCap.ToString());
            }
            if(def.category==ThingCategory.Plant) return root.Child(T("Plants"));
            if(def.category==ThingCategory.Pawn) return root.Child(T("Pawns"));
            if(def.thingCategories!=null)
                foreach(var c in def.thingCategories)
                {
                    var group=Category(c,0);
                    if(group!=root) return group;
                }
            if(def.IsApparel)return root.Child(T("Clothing"));
            if(def.IsWeapon)return root.Child(T("Weapons"));
            if(def.IsMedicine)return root.Child(T("Medicines"));
            if(def.ingestible!=null)return root.Child(T("Food"));
            if(def.IsStuff)return root.Child(T("Materials"));
            return root.Child(T("Misc"));
        }
        private readonly Dictionary<ThingDef,string> terms=new Dictionary<ThingDef,string>();
        private readonly Dictionary<ThingDef,ItemGroup> owners=new Dictionary<ThingDef,ItemGroup>();
        private readonly Dictionary<ThingDef,Texture2D> ready=new Dictionary<ThingDef,Texture2D>();
        private readonly Dictionary<Texture2D,bool> checkedTextures=new Dictionary<Texture2D,bool>();
        private readonly HashSet<ThingDef> rejected=new HashSet<ThingDef>();
        private readonly Dictionary<string,string> saved=new Dictionary<string,string>();
        private readonly Dictionary<ModContentPack,string> versions=new Dictionary<ModContentPack,string>();
        private IconLanguages languages;
        private readonly DefInjectionPackage original=LanguageDatabase.activeLanguage?.defInjections?.Find(x=>x.defType==typeof(ThingDef));
        private int restoreAt;
        private readonly System.WeakReference<Journal> journalRef;
        internal Journal owner => journalRef.TryGetTarget(out var value)?value:null;
        internal int Revision;
        internal int Count=>root.items.Count-root.invalid;
        internal bool Complete=>Done && (languages==null || languages.Complete);
        internal int Loaded=>ready.Count;
        internal Catalog(Journal journal)
        {
            journalRef=new System.WeakReference<Journal>(journal);
            root.expanded=true;
            var list=new ThingDef{defName=PlannerSearch.ListIcon,label=T("Title"),category=ThingCategory.Item};
            root.Child(T("Misc")).Add(list);
            terms[list]=PlannerSearch.Names;
            RefreshPawns();
        }
        internal const string Prefix="pawn:";
        private readonly Dictionary<string,System.WeakReference<Pawn>> pawns=new Dictionary<string,System.WeakReference<Pawn>>();
        private ItemGroup colony;
        internal void RefreshPawns()
        {
            if(Current.ProgramState!=ProgramState.Playing || Current.Game==null)return;
            SetPawns(RimWorld.PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction);
        }
        internal void SetPawns(IEnumerable<Pawn> current)
        {
            if(colony!=null){
                foreach(var def in colony.items)terms.Remove(def);
                root.items.RemoveAll(d=>pawns.ContainsKey(d.defName));
                colony.items.Clear();pawns.Clear();
            }
            foreach(var p in current){
                if(p==null || p.Destroyed || p.thingIDNumber<=0 || p.def==null)continue;
                string id=Prefix+p.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if(pawns.ContainsKey(id))continue;
                if(colony==null)colony=root.Child(T("ColonyPawns"));
                string name=Plain(p.LabelShort);
                var entry=new ThingDef{defName=id,label=name,category=ThingCategory.Pawn};
                pawns[id]=new System.WeakReference<Pawn>(p);
                colony.Add(entry);
                terms[entry]=PlannerSearch.Terms(name)+"|"+PlannerSearch.Terms(p.def.label)+"|"+PlannerSearch.Terms(colony.label);
            }
            Revision++;
        }
        internal string Portrait(Rect r,string id)
        {
            if(pawns.TryGetValue(id,out var weak) && weak.TryGetTarget(out var pawn) && !pawn.Destroyed && !pawn.Dead){
                if(UnityEngine.Event.current?.type==EventType.Repaint){
                    if(pawn.RaceProps?.Humanlike==true && pawn.Drawer?.renderer!=null){
                        var image=RimWorld.PortraitsCache.Get(pawn,new Vector2(64,64),Rot4.South);
                        if(image!=null)Verse.Widgets.DrawTextureFitted(r,image,1f);
                        else DrawRace(r,pawn.def);
                    }else DrawRace(r,pawn.def);
                }
                return Plain(pawn.LabelShort);
            }
            Icon(r,"Close",Dim);
            return T("Unavailable");
        }
        internal void DrawRace(Rect r,ThingDef def)
        {
            if(!Ready(def))Validate(def);
            if(ready.TryGetValue(def,out var tex))IconBook.Draw(r,def,tex);
            else Icon(r,"Close",Dim);
        }
        private static Texture2D RaceTexture(ThingDef def)
        {
            if(IconBook.Valid(def.uiIcon))return def.uiIcon;
            if(def.race==null)return null;
            if(def.race.Humanlike)return RimWorld.TexCommand.SelectCarriedPawn;
            try{
                var stages=def.race.AnyPawnKind?.lifeStages;
                if(stages!=null)for(int i=stages.Count-1;i>=0;i--){
                    var tex=stages[i]?.bodyGraphicData?.Graphic?.MatAt(Rot4.East)?.mainTexture as Texture2D;
                    if(IconBook.Valid(tex))return tex;
                }
            }catch(Exception){return null;}
            return null;
        }
        private string Stamp(ThingDef d)
        {
            var mod=d.modContentPack;
            string source="";
            if(mod!=null && !versions.TryGetValue(mod,out source))
                versions[mod]=source=mod.PackageId+"@"+mod.ModMetaData?.ModVersion;
            string key=source+"|"+d.uiIconPath+"|"+d.graphicData?.texPath+"|v1";
            uint h=2166136261;
            unchecked {foreach(char c in key)h=(h^c)*16777619;}
            return h.ToString("x8");
        }
        internal List<string> Snapshot()
        {
            var result=new List<string>(saved.Count);
            foreach(var pair in saved)result.Add(pair.Key+"|"+pair.Value);
            return result;
        }
        internal void Stop(){languages?.Stop();}
        internal bool Matches(ThingDef def,string query)
        {
            if(query.Length==0)return true;
            // Load alternate labels once, on the first nonempty icon search.
            if(languages==null)languages=new IconLanguages();
            return terms[def].Contains(query) ||
                (languages.labels!=null && languages.labels.TryGetValue(def.defName,out string synonyms) && synonyms.Contains(query)) ||
                (PlannerSearch.extra.TryGetValue(def.defName,out string extra) && extra.Contains(query));
        }
        private void Index(ThingDef def)
        {
            if(def==null || string.IsNullOrEmpty(def.defName) || string.IsNullOrWhiteSpace(def.label)) return;
            if(def.category!=ThingCategory.Item && def.category!=ThingCategory.Building &&
               def.category!=ThingCategory.Pawn && def.category!=ThingCategory.Plant) return;
            if(def.IsBlueprint || def.IsFrame || def.IsCorpse) return;
            // uiIcon is an existing reference field. Indexing never requests a texture or samples pixels.
            if(def.category!=ThingCategory.Pawn && ReferenceEquals(def.uiIcon,null) && string.IsNullOrWhiteSpace(def.uiIconPath) && string.IsNullOrWhiteSpace(def.graphicData?.texPath))return;
            if(def.category==ThingCategory.Pawn)saved.Remove(def.defName);
            else if(saved.TryGetValue(def.defName,out var memo)){
                if(memo.Length!=9 || (memo[0]!='+' && memo[0]!='-') || memo.Substring(1)!=Stamp(def))saved.Remove(def.defName);
                else if(memo[0]=='-')return;
            }
            ItemGroup group;
            try {group=Group(def);}
            catch(Exception){group=root.Child(T("Misc"));}
            group.Add(def);
            owners[def]=group;
            string other="";
            if(original?.injections!=null && original.injections.TryGetValue(def.defName+".label",out var injection))other=injection.replacedString;
            terms[def]=PlannerSearch.Terms(def.defName)+"|"+PlannerSearch.Terms(def.label)+"|"+PlannerSearch.Terms(other)+"|"+
                PlannerSearch.Terms(def.modContentPack?.Name)+"|"+PlannerSearch.Terms(group.label);
        }
        internal bool Ready(ThingDef def)=>def.defName==PlannerSearch.ListIcon || ready.ContainsKey(def) || pawns.ContainsKey(def.defName);
        internal void Draw(Rect r,ThingDef def)
        {
            if(ready.TryGetValue(def,out var tex))IconBook.Draw(r,def,tex);
            else if(def.defName==PlannerSearch.ListIcon)Icon(r,"Checklist",Pale);
            else if(pawns.ContainsKey(def.defName))Portrait(r,def.defName);
        }
        internal void Validate(ThingDef def)
        {
            if(Ready(def) || rejected.Contains(def))return;
            bool race=def.category==ThingCategory.Pawn;
            var tex=race?RaceTexture(def):def.uiIcon;
            bool ok=IconBook.Valid(tex);
            if(race && ok){ready[def]=tex;return;}
            bool save=ok;
            if(ok && !checkedTextures.TryGetValue(tex,out ok)){
                if(saved.TryGetValue(def.defName,out string state) && state[0]=='+') ok=true;
                else{
                    try{ok=IconBook.HasDetail(tex);}
                    catch(InvalidOperationException){ok=true;save=false;}
                    catch(Exception){ok=false;save=false;}
                }
                checkedTextures[tex]=ok;
            }
            if(save)saved[def.defName]=(ok?"+":"-")+Stamp(def);
            if(ok)ready[def]=tex;
            else{
                rejected.Add(def);
                if(owners.TryGetValue(def,out var group))for(var g=group;g!=null;g=g.parent)g.invalid++;
            }
        }
        internal void Advance()
        {
            if(!IconBook.On)return;
            if(languages?.Poll()==true)Revision++;
            if(Done)return;
            long end=Stopwatch.GetTimestamp()+Stopwatch.Frequency/1000;
            int count=0;
            var records=owner?.checkedIcons;
            do{
                if(records!=null && restoreAt<records.Count){
                    string rec=records[restoreAt++];
                    int sep=rec?.LastIndexOf('|')??-1;
                    if(sep>0 && rec.Length==sep+10)saved[rec.Substring(0,sep)]=rec.Substring(sep+1);
                }else Index(defs[at++]);
            }while(!Done && ++count<48 && Stopwatch.GetTimestamp()<end);
            if(Done){root.Sort();groups.Clear();}
        }
    }


    internal sealed class IconPicker : Sheet
    {
        private readonly Entry draft;
        private readonly Catalog book;
        private ItemGroup group;
        private string search="";
        private int seen;
        private readonly List<ThingDef> matches=new List<ThingDef>();
        private readonly List<ItemGroup> tree=new List<ItemGroup>();
        private Vector2 left,right;
        public IconPicker(Entry e) {draft=e;book=IconBook.Get();book.RefreshPawns();group=book.root;}
        public override Vector2 InitialSize=>new Vector2(Math.Min(800,UI.screenWidth-22),Math.Min(564,UI.screenHeight-26));
        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if(!IconBook.On) {Close();return;}
            if(book!=IconBook.Get()){Close();return;}
            LoadBatch();
        }
        private void Walk(ItemGroup g)
        {
            tree.Add(g);
            if(g.expanded)foreach(var c in g.children) Walk(c);
        }
        private void Reset() {Refresh();right=Vector2.zero;}
        private void Tree(Rect r)
        {
            tree.Clear();Walk(book.root);
            float w=r.width-18;
            left.y=Math.Max(0,Math.Min(left.y,tree.Count*30-r.height));
            Widgets.BeginScrollView(r,ref left,new Rect(0,0,w,tree.Count*30));
            for(int i=(int)(left.y/30);i<tree.Count && i*30<left.y+r.height;i++)
            {
                var g=tree[i];
                float x=0;
                for(var a=g.parent;a!=null && a!=book.root;a=a.parent) x+=12;
                var row=new Rect(0,i*30,w,29);
                if(g==group) Widgets.DrawHighlightSelected(row);
                Widgets.DrawHighlightIfMouseover(row);
                if(g!=book.root && g.children.Count>0) Icon(new Rect(x+3,row.y+7,15,15),g.expanded?"Down":"Next",Dim);
                Label(new Rect(x+21,row.y,w-x-62,29),g.label,Pale);
                Label(new Rect(w-42,row.y,40,29),(g.items.Count-g.invalid).ToString(),Dim,GameFont.Tiny,TextAnchor.MiddleRight);
                if(Hit(row))
                {
                    if(g!=book.root) g.expanded=!g.expanded;
                    group=g;search="";browsing=true;Reset();
                }
            }
            Widgets.EndScrollView();
        }
        private bool browsing;
        private int revision=-1,aliases=-1;
        private string key="";
        private void Refresh()
        {
            seen=0;matches.Clear();
            key=PlannerSearch.Normalize(search);
            revision=book.Revision;aliases=PlannerSearch.Revision;
        }
        private void LoadBatch()
        {
            if(!browsing && search.Length==0)return;
            if(revision!=book.Revision || aliases!=PlannerSearch.Revision)Refresh();
            var pool=search.Length>0?book.root.items:group.items;
            long end=Stopwatch.GetTimestamp()+Stopwatch.Frequency/1000;
            int checkedCount=0,scanned=0;
            while(seen<pool.Count && scanned++<192 && checkedCount<12){
                var def=pool[seen++];
                if(book.Matches(def,key)){
                    if(!book.Ready(def)) {book.Validate(def);checkedCount++;}
                    if(book.Ready(def))matches.Add(def);
                }
                if(Stopwatch.GetTimestamp()>=end)break;
            }
        }
        private void Grid(Rect r)
        {
            if(!browsing && search.Length==0){
                Label(new Rect(r.x+8,r.center.y-44,r.width-16,88),T("PickGroup"),Dim,GameFont.Small,TextAnchor.MiddleCenter,true);
                return;
            }
            var pool=matches;

            int cols=Math.Max(1,(int)((r.width-18)/55));
            float width=(r.width-18)/cols;
            int rows=(pool.Count+cols-1)/cols;
            right.y=Math.Max(0,Math.Min(right.y,rows*55-r.height));
            Widgets.BeginScrollView(r,ref right,new Rect(0,0,r.width-18,rows*55));
            int end=Math.Min(pool.Count,cols*((int)((right.y+r.height)/55)+1));
            for(int i=(int)(right.y/55)*cols;i<end;i++)
            {
                var def=pool[i];
                var cell=new Rect(width*(i%cols),i/cols*55,width-3,52);
                Box(cell,Side);
                if(draft.icons!=null && draft.icons.Contains(def.defName)) Widgets.DrawHighlightSelected(cell);
                Widgets.DrawHighlightIfMouseover(cell);
                book.Draw(new Rect(cell.center.x-21,cell.y+5,42,42),def);
                if(Mouse.IsOver(cell)) Tip(cell,draft.icons?.Contains(def.defName)==true?With("RemoveIcon",def.label):def.LabelCap.ToString());
                if(IconBook.RightClick(cell)){draft.icons?.Remove(def.defName);continue;}
                if(Hit(cell))
                {
                    if(draft.icons==null)draft.icons=new List<string>();
                    if(draft.icons.Contains(def.defName))draft.icons.Remove(def.defName);
                    else if(draft.icons.Count<6)draft.icons.Add(def.defName);
                    else Reject("Six");
                }
            }
            Widgets.EndScrollView();
        }
        public override void DoWindowContents(Rect r)
        {
            Header(r,T("Icons"));
            float split=Math.Min(246,r.width*.34f);
            var next=Field(new Rect(split+9,11,r.width-split-91,34),"ToDoList_IconSearch",search,T("IconSearch"),90);
            if(next!=search){search=next;Reset();}
            if(search.Length>0 && Tool(new Rect(r.width-76,12,30,30),"Close",T("Reset"),Dim,14)){search="";Reset();}
            Tree(new Rect(10,65,split-9,r.height-130));
            Grid(new Rect(split+9,65,r.width-split-18,r.height-155));
            float foot=r.height-87;
            var pool=search.Length>0?book.root.items:group.items;
            if(browsing || search.Length>0){
                var status=seen<pool.Count || !book.Complete ? With("Indexing",(seen*100/Math.Max(1,pool.Count)).ToString()) : With("Results",matches.Count.ToString());
                Label(new Rect(split+9,foot,109,23),status,Dim,GameFont.Tiny);
            }
            Label(new Rect(split+120,foot,r.width-split-128,23),T("RemoveHint"),Dim,GameFont.Tiny,TextAnchor.MiddleRight);
            Label(new Rect(14,r.height-52,split-18,34),book.Status,Dim);
            IconBook.Strip(draft,split+9,r.height-52,true);
            if(Button(new Rect(r.width-127,r.height-53,110,35),T("Apply"))) Close();
        }
    }
}
