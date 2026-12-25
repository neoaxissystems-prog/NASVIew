// SPDX-License-Identifier: GPL-3.0-only
using System.Reflection;
[assembly:AssemblyCompany("Neo Axis Systems")]
[assembly:AssemblyCopyright("© 2026 Neo Axis Systems")]
[assembly:AssemblyInformationalVersion("0.36.1-preview.1")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

internal static class Terms {
 internal static string Read(bool english){
  using(var data=typeof(Terms).Assembly.GetManifestResourceStream(english?"LicenseEn":"LicenseJa"))
  using(var reader=new System.IO.StreamReader(data))return reader.ReadToEnd();
 }
}
