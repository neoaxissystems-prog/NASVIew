// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.IO;
using System.Linq;

internal static class Lang {
 static readonly bool SystemEnglish=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ja";
 public static int Mode {get;private set;}
 public static bool English {get;private set;}
 static Lang(){
  string code="";
  try{
   var path=Profile.Settings;
   try{code=Profile.SmallFile(path)[24];}catch{}
   if(code!="ja"&&code!="en"&&code!="system")code=Profile.SmallFile(path+".bak")[24];
  }catch{}
  Set(code=="ja"?1:code=="en"?2:0);
 }
 public static string Code(int mode){return mode==1?"ja":mode==2?"en":"system";}
 public static bool Set(int mode){
  bool before=English;
  Mode=mode;
  English=mode==2||(mode==0&&SystemEnglish);
  return before!=English;
 }
 public static string T(string japanese,string english){return English?english:japanese;}
}
