using System;
using System.Globalization;
using UnityEngine;
using Verse;
using static ToDoList.Planner.Words;
using static ToDoList.Planner.Ink;

namespace ToDoList.Planner
{
    internal static class ClockText
    {
        public const int Hour=2500;
        public const int Day=60000;
        public const int Warning=6*Hour;
        public static string Duration(long ticks)
        {
            ticks=Math.Abs(ticks);
            if(ticks<Hour) return T("UnderHour");
            if(ticks<Day) return ticks<2*Hour ? T("OneHour") : With("Hours",(ticks/Hour).ToString());
            double days=Math.Round(ticks/(double)Day,1,MidpointRounding.AwayFromZero);
            return With(days==1?"OneDay":"Days",days.ToString("F1",CultureInfo.InvariantCulture));
        }
        public static string Limit(Entry e,int now) => e.deadline==now ? T("ExpiredNow") :
            e.deadline<now && now-e.deadline<Hour ? T("JustExpired") :
            With(e.deadline>now?"Left":"Overdue",Duration((long)e.deadline-now));
        public static string Reminder(Entry e,int now) => e.due==now ? T("Now") :
            With(e.due>now?"Upcoming":"Ago",Duration((long)e.due-now));
        public static string Age(Entry e,int now) => e.created<0 ? "" : With("Age",Duration(Math.Max(0,now-e.created)));
        public static Color Tone(int time,int now) => time<=now ? Red : time-now<=Warning ? Orange : Dim;
        public static string Symbol(int c) => c==1?"Mail":c==2?"BellMail":"Bell";
        public static string Channel(int c) => T(c==1?"Letter":c==2?"Both":"Notification");
        public static int Lines(Entry e) => e.done ? 0 : (e.deadline>=0 ? 1:0)+(e.due>=0 ? 1:0);
        public static string Summary(Entry e)
        {
            int now=e.Clock;
            string s=Age(e,now);
            if(!e.done && e.deadline>=0) s+="\n"+Limit(e,now);
            if(!e.done && e.due>=0) s+="\n"+Reminder(e,now)+" · "+Channel(e.channel);
            if(e.notes.Length>0) s+="\n"+Plain(e.notes);
            return s.Trim();
        }
        internal static float HeightFor(Entry e,float width)
        {
            int lines=Lines(e);
            if(lines==0)return 0;
            int n=lines+(e.created>=0?1:0);
            return width>=n*146 ? 21 : 21*n;
        }
        public static void Draw(Entry e,float x,float y,float w,bool pinned)
        {
            if(e.done || !e.Timed) return;
            int now=Journal.Now;
            int count=Lines(e)+(e.created>=0&&!pinned?1:0);
            bool wide=!pinned && HeightFor(e,w)==21;
            float span=wide ? w/count : w;
            if(!pinned && e.created>=0)
            {
                Label(new Rect(x,y,span-3,21),Age(e,now),Dim,GameFont.Tiny);
                if(wide)x+=span;else y+=21;
            }
            if(e.deadline>=0)
            {
                LineText(x,y,span,"Clock",Limit(e,now),Tone(e.deadline,now));
                if(wide)x+=span;else y+=21;
            }
            if(e.due>=0)
                LineText(x,y,span,Symbol(e.channel),Reminder(e,now),Tone(e.due,now));
        }
        private static void LineText(float x,float y,float w,string icon,string s,Color color)
        {
            ChannelIcon(new Rect(x,y+3,15,15),icon,color);
            float dx=icon=="BellMail"?37:20;
            Label(new Rect(x+dx,y,w-dx,21),s,color,GameFont.Tiny);
        }
    }
}
