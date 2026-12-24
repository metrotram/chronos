param([switch]$Test,[string]$NSIS)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
  & '.\style\pack.ps1'
  $d="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
  if(!(Test-Path "$d\csc.exe")){ $d="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319" }
  $name='Chronos'
  $mode=@('/target:winexe')
  if($Test){ $mode=@('/target:exe','/define:UNITTEST','/main:Chronos.ReleaseQA','ReleaseQA.cs');$name='ReleaseQA' }
  & "$d\csc.exe" /nologo /utf8output /codepage:65001 /optimize+ "/out:$name.exe" /win32manifest:clock.manifest /win32icon:clock.ico "/lib:$d\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,PresentationCore.dll,WindowsBase.dll,PresentationFramework.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,Accessibility.dll "/resource:style\Chronos.g.resources,$name.g.resources" @mode App.cs Face.cs UI.cs Window.cs Cities.cs Bar.cs
  if($LASTEXITCODE -ne 0){throw 'Compilation error'}
  if($NSIS -and !$Test){
    & $NSIS /V2 Installer.nsi
    if($LASTEXITCODE -ne 0){throw 'NSIS error'}
  }
}finally{Pop-Location}
