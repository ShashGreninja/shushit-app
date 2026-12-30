# Packs Shushit for the Microsoft Store, using the package builder that comes with Windows.
#   .\store\package.ps1            an unsigned test package, to install on your own PC
#   .\store\package.ps1 -Store     the one to upload to Partner Center. Windows won't install it until the Store signs it
# Store versions can't start with 0, and must end with 0.
param([switch]$Store, [string]$Version = '1.1.1.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $root 'bin\store'
if ($Version -notmatch '^[1-9]\d*\.\d+\.\d+\.0$') { throw "The Store won't take version $Version" }
if ($Store) {
    # From Product identity in Partner Center. They have to match it exactly, and anyone can see them in the published app
    $Name = 'ShaswatSuman.Shushit'; $Publisher = 'CN=352255CA-BBBE-4F45-84AA-D711DF6F5576'; $PublisherName = 'Shaswat Suman'
    $file = Join-Path $out 'Shushit.msix'
} else {
    # Windows only installs an unsigned package if its publisher has this mark, which also keeps it apart from the real one
    $Name = 'Shushit.Test'; $Publisher = 'CN=Shushit Test, OID.2.25.311729368913984317654407730594956997722=1'; $PublisherName = 'Shushit test build'
    $file = Join-Path $out 'Shushit-test.msix'
}

& (Join-Path $root 'build.ps1') -Store -Out $out

$manifest = [IO.File]::ReadAllText("$PSScriptRoot\AppxManifest.xml")
$values = @{ Name = $Name; Publisher = $Publisher; PublisherName = $PublisherName; Version = $Version }
foreach ($k in $values.Keys) { $manifest = $manifest.Replace("{$k}", [Security.SecurityElement]::Escape($values[$k])) }

Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public static class Packer {
  [StructLayout(LayoutKind.Sequential)] struct PackageSettings { [MarshalAs(UnmanagedType.Bool)] public bool Zip32; [MarshalAs(UnmanagedType.IUnknown)] public object HashMethod; }
  [ComImport, Guid("beb94909-e451-438b-b5a7-d79e767b75d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IFactory { IWriter CreatePackageWriter(IStream output, ref PackageSettings settings); [return: MarshalAs(UnmanagedType.IUnknown)] object CreatePackageReader(IStream input); }
  [ComImport, Guid("9099e33b-246f-41e4-881a-008eb613f858"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IWriter { void AddPayloadFile([MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string type, int compression, IStream input); void Close(IStream manifest); }
  [ComImport, Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781")] class Factory { }
  [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateStreamOnFileEx(string file, uint mode, uint attributes, bool create, IntPtr template, out IStream stream);
  [DllImport("shlwapi.dll")] static extern IStream SHCreateMemStream(byte[] data, uint length);
  [DllImport("urlmon.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void CreateUri(string uri, uint flags, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object result);
  static IStream Read(string file) { IStream s; SHCreateStreamOnFileEx(file, 0x20, 0, false, IntPtr.Zero, out s); return s; }
  public static void Pack(string output, byte[] manifest, string[] names, string[] files) {
    var factory = (IFactory)new Factory(); IStream s; SHCreateStreamOnFileEx(output, 0x1012, 0x80, true, IntPtr.Zero, out s);
    var settings = new PackageSettings { Zip32 = true }; CreateUri("http://www.w3.org/2001/04/xmlenc#sha256", 1, IntPtr.Zero, out settings.HashMethod);
    IWriter w = factory.CreatePackageWriter(s, ref settings);
    for (int i = 0; i < files.Length; i++) {
      bool picture = names[i].EndsWith(".png"); IStream f = Read(files[i]);
      w.AddPayloadFile(names[i], picture ? "image/png" : "application/octet-stream", picture ? 0 : 1, f); Marshal.ReleaseComObject(f);
    }
    w.Close(SHCreateMemStream(manifest, (uint)manifest.Length)); Marshal.ReleaseComObject(w); Marshal.ReleaseComObject(s);
    // Reading it back makes Windows check it
    IStream back = Read(output); Marshal.ReleaseComObject(factory.CreatePackageReader(back)); Marshal.ReleaseComObject(back);
  }
}
"@
$images = Get-ChildItem "$PSScriptRoot\images\*.png"
$names = @('Shushit.exe') + ($images | ForEach-Object { "images\$($_.Name)" })
$files = @("$out\Shushit.exe") + ($images | ForEach-Object FullName)
if (Test-Path $file) { Remove-Item $file }
[Packer]::Pack($file, [Text.Encoding]::UTF8.GetBytes($manifest), $names, $files)
"Packed $file ($([Math]::Round((Get-Item $file).Length / 1KB)) KB)"
