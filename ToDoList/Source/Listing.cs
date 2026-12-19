using System;
using System.Reflection;
using Verse;

namespace ToDoList.Planner
{
    internal static class Listing
    {
        private static ModContentPack owner;
        private static ModMetaData lastMod;
        private static LoadedLanguage lastLanguage;
        private static string title;
        private static bool initialized;

        internal static void Initialize(ModContentPack pack)
        {
            owner=pack;
            Refresh();
            if(initialized) return;
            initialized=true;
            // RimWorld reconstructs metadata when opening the Mods page.
            // If Harmony is already loaded, refresh before the first row is drawn.
            try
            {
                foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if(assembly.GetName().Name!="0Harmony") continue;
                    var harmony=assembly.GetType("HarmonyLib.Harmony");
                    var method=assembly.GetType("HarmonyLib.HarmonyMethod");
                    if(harmony==null || method==null) continue;
                    var patch=harmony.GetMethod("Patch",new[]{typeof(MethodBase),method,method,method,method});
                    if(patch==null) continue;
                    var instance=Activator.CreateInstance(harmony,"todolist.planner.metadata");
                    var callback=typeof(Listing).GetMethod(nameof(Refresh),BindingFlags.Static|BindingFlags.NonPublic);
                    var postfix=Activator.CreateInstance(method,callback);
                    patch.Invoke(instance,new object[]{typeof(ModLister).GetMethod(nameof(ModLister.RebuildModList)),null,postfix,null,null});
                    break;
                }
            }
            catch(Exception e)
            {
                Log.Warning("To-Do List - "+e.GetBaseException().Message);
            }
        }

        private static void Refresh()
        {
            if(owner!=null) Category(owner);
        }

        internal static string Category(ModContentPack pack)
        {
            var language=LanguageDatabase.activeLanguage;
            if(language==null) return pack.Name;
            var mod=pack.ModMetaData;
            if(lastMod==mod && lastLanguage==language) return title;
            lastMod=mod;
            lastLanguage=language;
            title="[DSK] "+Words.T("Title");
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            typeof(ModContentPack).GetField("nameInt",flags)?.SetValue(pack,title);
            if(mod==null) return title;
            var data=typeof(ModMetaData).GetField("meta",flags)?.GetValue(mod);
            data?.GetType().GetField("name")?.SetValue(data,title);
            typeof(ModMetaData).GetField("descriptionCached",flags)?.SetValue(mod,Words.T("ModDescription"));
            return title;
        }
    }
}
