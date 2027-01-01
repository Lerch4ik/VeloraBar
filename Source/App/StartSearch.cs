using System;
using System.Linq;

internal sealed partial class Aura {
 // One query per refresh. Conversion only affects matching, never the input,
 // the active keyboard layout or the path used when Enter launches a result.
 sealed class StartSearch {
  internal const int NoMatch=Int32.MaxValue;
  const int EditPenalty=16;
  const string English="`qwertyuiop[]asdfghjkl;'zxcvbnm,.";
  const string Russian="ёйцукенгшщзхъфывапролджэячсмитьбю";
  readonly string[] forms;
  readonly int edits;

  internal StartSearch(string query){
   string text=query.ToLowerInvariant();
   // Converting each way also handles a layout switch partway through a word.
   forms=text.Length<2?new[]{text}:new[]{
    text,ConvertKeys(text,Russian,English),
    ConvertKeys(text,English+"~{}:\"<>",Russian+"ёхъжэбю")
   }.Distinct(StringComparer.Ordinal).ToArray();
   if(text.Length<=64&&text.Count(Char.IsLetter)>=4)edits=text.Length>=8?2:1;
  }
  static string ConvertKeys(string text,string from,string to){
   var chars=text.ToCharArray();
   for(int i=0;i<chars.Length;i++){
    int key=from.IndexOf(chars[i]);
    if(key>=0)chars[i]=to[key];
   }
   return new string(chars);
  }
  internal int Rank(IGrouping<string,Entry> group){
   int best=NoMatch;
   foreach(var app in group){
    best=Math.Min(best,Rank(app.title));
    var tool=WindowsTool.Find(app.path);
    if(tool!=null){
     if(app.title!=tool.Title)best=Math.Min(best,Rank(tool.Title));
     foreach(var alias in tool.Aliases)best=Math.Min(best,Rank(alias));
    }
    if(best==0)return best;
   }
   if(group.Key==ExplorerTarget)foreach(string name in ExplorerNames)best=Math.Min(best,Rank(name));
   return best;
  }
  int Rank(string name){
   string title=name.ToLowerInvariant();
   int best=NoMatch;
   // Prefer exact names, prefixes, words, then substrings. The typed spelling
   // wins ties with its keyboard alternatives within each match type.
   foreach(string term in forms){
    int at=title.IndexOf(term,StringComparison.Ordinal);
    if(at<0)continue;
    int score=at==0?(term.Length==title.Length?0:2):Char.IsLetterOrDigit(title[at-1])?6:4;
    best=Math.Min(best,score+(term==forms[0]?0:1));
   }
   if(best!=NoMatch||edits==0)return best;
   // Only compare at word starts. Each edit outweighs all tie breakers:
   // partial word (8), non-leading (4), trailing words (2), layout (1).
   for(int i=0;i<=title.Length-forms[0].Length+edits;i++){
    if(!Char.IsLetterOrDigit(title[i])||i>0&&Char.IsLetterOrDigit(title[i-1]))continue;
    foreach(string term in forms){
     int cost=TypoCost(title,i,term,0,edits);
     if(cost!=NoMatch)best=Math.Min(best,cost+(i==0?0:4)+(term==forms[0]?0:1));
    }
   }
   return best;
  }
  // Skip shared runs, then try one insertion, deletion, substitution or
  // adjacent transposition. Depth is capped at two without a matrix per app.
  static int TypoCost(string title,int i,string term,int j,int left){
   while(i<title.Length&&j<term.Length&&title[i]==term[j]){i++;j++;}
   if(j==term.Length)return i==title.Length?0:Char.IsLetterOrDigit(title[i])?8:2;
   if(left==0)return NoMatch;
   int cost=TypoCost(title,i,term,j+1,left-1);
   if(i<title.Length){
    cost=Math.Min(cost,TypoCost(title,i+1,term,j,left-1));
    cost=Math.Min(cost,TypoCost(title,i+1,term,j+1,left-1));
    if(i+1<title.Length&&j+1<term.Length&&title[i]==term[j+1]&&title[i+1]==term[j])
     cost=Math.Min(cost,TypoCost(title,i+2,term,j+2,left-1));
   }
   return cost==NoMatch?NoMatch:cost+EditPenalty;
  }
 }
}
