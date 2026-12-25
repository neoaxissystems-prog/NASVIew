// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
internal static class Profile {
 internal static string Base {get{return AppDomain.CurrentDomain.BaseDirectory;}}
 internal static bool Portable=File.Exists(Path.Combine(Base,"NASVIew.portable"))||File.Exists(Path.Combine(Base,"NagiView.portable"));
 internal static string Root {get{return Portable?Path.Combine(Base,"NagiViewData"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NagiView");}}
 internal static string[] SmallFile(string path){
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
   if(f.Length>65536)throw new InvalidDataException();
   using(var reader=new StreamReader(f)){
    var lines=new System.Collections.Generic.List<string>();
    string line;while((line=reader.ReadLine())!=null){
     if(lines.Count>=64)throw new InvalidDataException();
     lines.Add(line);
    }
    return lines.ToArray();
   }
  }
 }
 internal static string Settings {get{return Path.Combine(Root,"settings.txt");}}
}
