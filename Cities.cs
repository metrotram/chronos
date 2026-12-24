using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace Chronos
{
    internal sealed class City
    {
        public readonly TimeZoneInfo Zone;
        public readonly string Alias;
        public string Name {get {return Alias.Length>0?Alias:DefaultName(Zone);}}
        public City(TimeZoneInfo zone,string alias="")
        {
            Zone=zone;
            Alias=Short((alias??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ").Trim(),32,false);
        }
        public string Time(DateTime utc,bool seconds)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(utc,Zone).ToString(seconds?"HH:mm:ss":"HH:mm",CultureInfo.InvariantCulture);
        }
        public static string Short(string value,int length,bool dots=true)
        {
            if(value.Length<=length)return value;
            int n=length-(dots?1:0);
            if(n>0&&Char.IsHighSurrogate(value[n-1]))n--;
            return value.Substring(0,n).TrimEnd()+(dots?"…":"");
        }
        public static string DefaultName(TimeZoneInfo zone)
        {
            if(zone.Id=="Kaliningrad Standard Time")return "Калининград";
            if(zone.Id=="Russian Standard Time")return "Москва";
            if(zone.Id=="UTC")return "UTC";
            var full=zone.DisplayName;
            int end=full.IndexOf(')');
            string name=full.Substring(end+1).Split(',')[0].Trim();
            if(name.Length==0)return zone.Id;
            return name;
        }
        public static readonly TimeZoneInfo[] All=TimeZoneInfo.GetSystemTimeZones().ToArray();
        public static TimeZoneInfo Find(string id){return All.FirstOrDefault(z=>z.Id==id);}
        public static City[] Defaults()
        {
            return new[]{new City(Find("Kaliningrad Standard Time")??TimeZoneInfo.Utc,"Кёниг"),
                new City(Find("Russian Standard Time")??TimeZoneInfo.Local)};
        }
        public static City[] Read(string[] lines)
        {
            var list=new List<City>();
            if(lines.Length>=10 && lines[7]=="clocks-v1")
                for(int i=8;i+1<lines.Length && list.Count<4;i+=2)
                {
                    var z=Find(lines[i]);
                    if(z!=null)list.Add(new City(z,lines[i+1]));
                }
            return list.Count==0?Defaults():list.ToArray();
        }
        public static string Hint(City[] cities,DateTime utc)
        {
            int cap=Math.Min(24,(63-3*(cities.Length-1))/cities.Length-6);
            return String.Join(" · ",cities.Select(z=>Short(z.Name,cap)+" "+z.Time(utc,false)));
        }
        public static string SearchIndex(TimeZoneInfo z)
        {
            string s=Display(z)+" "+z.Id+" "+DefaultName(z);
            switch(z.Id)
            {
                case "Eastern Standard Time":return s+" Нью-Йорк Нью Йорк New York Вашингтон Торонто";
                case "Pacific Standard Time":return s+" Сан-Франциско Лос-Анджелес Сиэтл Ванкувер Los Angeles";
                case "Central Standard Time":return s+" Чикаго Даллас Chicago";
                case "Mountain Standard Time":return s+" Денвер Denver";
                case "W. Europe Standard Time":return s+" Берлин Вена Рим Амстердам Berlin Rome";
                case "Romance Standard Time":return s+" Париж Мадрид Брюссель Paris Madrid";
                case "GMT Standard Time":return s+" Лондон Лиссабон Дублин London";
                case "Tokyo Standard Time":return s+" Токио Tokyo";
                case "China Standard Time":return s+" Шанхай Пекин Гонконг Beijing Shanghai";
                case "Arabian Standard Time":return s+" Дубай Dubai";
                case "Kaliningrad Standard Time":return s+" Кёниг";
                case "Russian Standard Time":return s+" Москва Санкт-Петербург Moscow Петербург";
                case "India Standard Time":return s+" Дели Мумбаи Bangalore";
                default: return s;
            }
        }
        public static string Display(TimeZoneInfo zone)
        {
            string s=zone.DisplayName;
            if(zone.Id=="Russian Standard Time" && !s.Contains("Москва"))s+=" · Москва";
            if(zone.Id=="Kaliningrad Standard Time" && !s.Contains("Калининград"))s+=" · Калининград";
            return s;
        }
    }

}
