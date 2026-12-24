$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$writer=[System.Resources.ResourceWriter]::new((Join-Path $root 'Chronos.g.resources'))
try{
 foreach($name in '400Regular','600SemiBold','800ExtraBold'){
   $f=Join-Path $root "package\$name\Manrope_$name.ttf"
   $writer.AddResource("fonts/$($name.ToLowerInvariant()).ttf",[System.IO.File]::OpenRead($f),$true)
 }
 foreach($png in (Get-ChildItem -LiteralPath $root -File -Filter 'img*.png')){
  $writer.AddResource("icons/$($png.Name.ToLowerInvariant())",[System.IO.File]::OpenRead($png.FullName),$true)
 }
 $writer.AddResource("licenses/manrope.txt",[System.IO.File]::OpenRead((Join-Path $root 'package\LICENSE_FONT')),$true)
 $writer.Generate()
}finally{$writer.Close()}
