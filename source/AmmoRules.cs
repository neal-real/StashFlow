using System;
using System.Linq;
namespace StashFlow;
internal static class AmmoRules{
    // Accept plain integers and grouped ruble values, never concatenate unrelated digits.
    internal static bool Fee(string text,out long rub){
        rub=0;
        if(string.IsNullOrWhiteSpace(text))return false;
        string s=text.Trim().TrimEnd('₽').Trim().Replace('\u00a0',' ').Replace('\u202f',' ').Replace('\u2009',' ').Replace(',',' ');
        var groups=s.Split(' ');
        if(groups.Length>1&&(groups[0].Length>3||groups.Skip(1).Any(g=>g.Length!=3)))return false;
        return groups.All(g=>g.Length>0&&g.All(char.IsAsciiDigit))&&long.TryParse(string.Concat(groups),out rub);
    }
}
