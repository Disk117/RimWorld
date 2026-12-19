using System;
using System.Collections.Generic;
using System.IO;
using System.Formats.Tar;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using RimWorld;
using Verse;

namespace ToDoList.Planner
{
    public static class PlannerSearch
    {
        private static readonly FieldInfo optionFilter=typeof(Dialog_Options).GetField("modFilter",BindingFlags.NonPublic|BindingFlags.Instance);
        internal const string ListIcon="ToDoList_Checklist";
        internal static readonly string Names=Join("To-Do List","To Do","Todo","待办清单","待辦清單","清单","清單","checklist");
        internal static int Revision;
        internal static readonly Dictionary<string,string> extra=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public static string Normalize(string text)
        {
            if(string.IsNullOrEmpty(text))return "";
            string value;
            try{value=text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();}
            catch(ArgumentException){value=text.ToLowerInvariant();}
            var buf=new StringBuilder(value.Length);
            const string tones="āáǎàēéěèīíǐìōóǒòūúǔùǖǘǚǜü";
            for(int i=0;i<value.Length;i++){
                char c=value[i];
                if(char.IsSurrogatePair(value,i)){buf.Append(c).Append(value[++i]);continue;}
                if(c<128){if(char.IsLetterOrDigit(c))buf.Append(c);continue;}
                int t=tones.IndexOf(c);
                if(t>=0){buf.Append("aeiouvv"[t/4]);continue;}
                if(char.IsLetterOrDigit(c) || char.IsSymbol(c) ||
                    (char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark
                     or System.Globalization.UnicodeCategory.SpacingCombiningMark
                     or System.Globalization.UnicodeCategory.EnclosingMark))buf.Append(c);
            }
            return buf.ToString();
        }
        internal static string Terms(string name)
        {
            var plain=Normalize(name);
            StringBuilder full=null,initials=null;
            for(int i=0;i<plain.Length;i++){
                char c=plain[i];
                string syllable=Readings.Get(c);
                if(syllable.Length==0){full?.Append(c);initials?.Append(c);continue;}
                if(full==null){
                    full=new StringBuilder().Append(plain,0,i);
                    initials=new StringBuilder().Append(plain,0,i);
                }
                char prev=i>0?plain[i-1]:' ',next=i+1<plain.Length?plain[i+1]:' ';
                if(c=='重' && "建复複启啟庆慶做新装裝".Contains(next))syllable="chong";
                if(c=='行' && "银銀行".Contains(prev))syllable="hang";
                if((c=='长'||c=='長') && "生队隊成首市酋".Contains(prev))syllable="zhang";
                if((c=='种'||c=='種') && next=='植')syllable="zhong";
                full.Append(syllable);initials.Append(syllable[0]);
            }
            if(full==null)return plain;
            string result=plain+"|"+full+"|"+initials;
            return result.Contains('v')?result+"|"+full.ToString().Replace('v','u'):result;
        }
        internal static bool Found(string text,string raw,string q) =>
            !string.IsNullOrEmpty(text) && (text.IndexOf(raw,StringComparison.OrdinalIgnoreCase)>=0 ||
                (q.Length!=0 && Terms(text).Contains(q)));
        private static string Join(params string[] names)
        {
            var s=new StringBuilder();
            foreach(string name in names) if(!string.IsNullOrEmpty(name))s.Append(Terms(name)).Append('|');
            return s.ToString();
        }
        public static bool Matches(string query,params string[] names)
        {
            if(string.IsNullOrWhiteSpace(query)) return true;
            var q=Normalize(query);
            if(q.Length==0 || names==null)return false;
            foreach(string name in names) if(Terms(name).Contains(q))return true;
            return false;
        }
        public static void RegisterIconAliases(string defName,params string[] names)
        {
            if(string.IsNullOrWhiteSpace(defName) || names==null)return;
            string addition=Join(names);
            if(addition.Length==0)return;
            extra.TryGetValue(defName,out string old);
            if(old!=null && old.Contains(addition))return;
            extra[defName]=old+addition;Revision++;
        }
        public static string SettingsTitle(string title,params string[] aliases)
            => ForFilter(title,CurrentFilter(),Join(aliases));
        private static string CurrentFilter()
        {
            var dialog=Find.WindowStack?.WindowOfType<Dialog_Options>();
            return dialog==null?null:optionFilter?.GetValue(dialog) as string;
        }
        internal static string ForFilter(string title,string query,string keys)
        {
            if(string.IsNullOrWhiteSpace(query) || title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return title;
            string q=Normalize(query);
            return q.Length>0 && (keys.Contains(q)||Terms(title).Contains(q))?title+" ("+Words.Plain(query)+")":title;
        }
        private static string previous,filter,display;
        internal static string OurTitle(string title)
        {
            string query=CurrentFilter();
            if(title!=previous || query!=filter){previous=title;filter=query;display=ForFilter(title,query,Names);}
            return display;
        }
    }

    // Only immutable path strings enter the worker. Game and texture objects stay on the game thread.
    internal sealed class IconLanguages
    {
        private readonly CancellationTokenSource cancel=new CancellationTokenSource();
        private readonly Task<Dictionary<string,string>> pending;
        internal Dictionary<string,string> labels;
        internal bool Complete=>pending==null || labels!=null;
        internal IconLanguages()
        {
            var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var mod in LoadedModManager.RunningModsListForReading)
                if(mod?.foldersToLoadDescendingOrder!=null)
                    foreach(var folder in mod.foldersToLoadDescendingOrder)
                        if(!string.IsNullOrEmpty(folder)) dirs.Add(Path.Combine(folder,"Languages"));
            if(dirs.Count!=0)pending=Task.Run(()=>Read(dirs,cancel.Token));
        }
        internal void Stop(){cancel.Cancel();}
        internal bool Poll()
        {
            if(Complete || !pending.IsCompleted)return false;
            labels=pending.Status==TaskStatus.RanToCompletion?pending.Result:new Dictionary<string,string>();
            if(pending.IsFaulted)Log.Warning("To-Do List - "+pending.Exception.GetBaseException().Message);
            return true;
        }
        private static readonly string[] Supported={"ChineseSimplified","ChineseTraditional","English"};
        internal static Dictionary<string,string> Read(IEnumerable<string> dirs,CancellationToken token)
        {
            var labels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string dir in dirs)
            {
                if(token.IsCancellationRequested)break;
                try{
                    if(!Directory.Exists(dir))continue;
                    foreach(string path in Directory.EnumerateFileSystemEntries(dir))
                    {
                        string name=Path.GetFileName(path);
                        if(!Array.Exists(Supported,l=>name.StartsWith(l,StringComparison.OrdinalIgnoreCase))) continue;
                        if(token.IsCancellationRequested)return labels;
                        try{
                            if(name.EndsWith(".tar",StringComparison.OrdinalIgnoreCase)){
                                using(var fs=File.OpenRead(path))
                                using(var tar=new TarReader(fs)){
                                    TarEntry e;
                                    while(!token.IsCancellationRequested && (e=tar.GetNextEntry())!=null){
                                        if(e.DataStream==null || e.Length>16777216)continue;
                                        var key="/"+e.Name.Replace('\\','/');
                                        if(key.IndexOf("/DefInjected/ThingDef/",StringComparison.OrdinalIgnoreCase)>=0 &&
                                           key.EndsWith(".xml",StringComparison.OrdinalIgnoreCase))
                                            ReadLabels(e.DataStream,labels);
                                    }
                                }
                            } else {
                                var sub=Path.Combine(path,"DefInjected","ThingDef");
                                if(!Directory.Exists(sub))continue;
                                foreach(string xml in Directory.EnumerateFiles(sub,"*.xml",SearchOption.AllDirectories)){
                                    if(token.IsCancellationRequested)return labels;
                                    using(var file=File.OpenRead(xml)) if(file.Length<=16777216)ReadLabels(file,labels);
                                }
                            }
                        }catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is FormatException){}
                    }
                }catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException){}
            }
            return labels;
        }
        private static void ReadLabels(Stream stream,Dictionary<string,string> dict)
        {
            try{
                using(var xml=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16777216})){
                    while(xml.Read()){
                        if(xml.NodeType!=XmlNodeType.Element || xml.Depth!=1 || xml.IsEmptyElement)continue;
                        string key=xml.Name;
                        if(!key.EndsWith(".label",StringComparison.OrdinalIgnoreCase)||key.IndexOf('.')!=key.Length-6)continue;
                        key=key.Substring(0,key.Length-6);
                        string value=PlannerSearch.Terms(xml.ReadString());
                        if(value.Length==0 || value=="todo")continue;
                        dict.TryGetValue(key,out string old);
                        if(old==null || !old.Contains(value+"|"))dict[key]=old+value+"|";
                    }
                }
            }catch(XmlException){}
        }
    }
}
