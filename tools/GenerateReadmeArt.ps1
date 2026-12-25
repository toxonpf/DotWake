param([string]$OutputRoot=(Join-Path $PSScriptRoot "..\docs"))
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing

$ffmpeg=(Get-Command ffmpeg -ErrorAction Stop).Source
$work=Join-Path ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\dist"))) ("readme-art-"+[Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $work -Force|Out-Null
function Color([int]$r,[int]$g,[int]$b){[Drawing.Color]::FromArgb($r,$g,$b)}
function Round([float]$x,[float]$y,[float]$w,[float]$h,[float]$radius){$p=[Drawing.Drawing2D.GraphicsPath]::new();$d=2*$radius;$p.AddArc($x,$y,$d,$d,180,90);$p.AddArc($x+$w-$d,$y,$d,$d,270,90);$p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90);$p.AddArc($x,$y+$h-$d,$d,$d,90,90);$p.CloseFigure();$p}
function WriteText($g,[string]$text,[float]$x,[float]$y,[float]$size,$color,[string]$font="Segoe UI"){
 $f=[Drawing.Font]::new($font,$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel);$b=[Drawing.SolidBrush]::new($color);try{$g.DrawString($text,$f,$b,$x,$y)}finally{$f.Dispose();$b.Dispose()}
}
function VoicePebble($g,[double]$t){
 $state=$g.Save();$g.TranslateTransform(722,130);$g.RotateTransform([single](2*[Math]::Sin(2*[Math]::PI*$t/4)));$g.TranslateTransform(-87,-80-[single](7*[Math]::Sin(2*[Math]::PI*$t/4)))
 $p=[Drawing.Drawing2D.GraphicsPath]::new();$p.AddBezier(8,69,0,44,17,22,43,27);$p.AddBezier(43,27,45,6,68,-2,86,12);$p.AddBezier(86,12,105,-2,131,12,132,37);$p.AddBezier(132,37,156,36,173,58,162,82);$p.AddBezier(162,82,174,104,155,130,132,126);$p.AddBezier(132,126,120,150,91,155,74,138);$p.AddBezier(74,138,54,150,26,136,27,111);$p.AddBezier(27,111,5,108,-4,87,8,69);$p.CloseFigure()
 $mat=[Drawing.Drawing2D.PathGradientBrush]::new($p);$mat.CenterPoint=[Drawing.PointF]::new(71,52);$mat.CenterColor=(Color 255 254 251);$mat.SurroundColors=@((Color 218 218 215));$g.FillPath($mat,$p)
 $blink=[single][Math]::Exp(-[Math]::Pow(($t-1.6)/0.12,2));$h=[single](19-17*$blink);$ink=[Drawing.SolidBrush]::new((Color 34 34 34));$g.FillEllipse($ink,63,72-$h/2,11,$h);$g.FillEllipse($ink,99,72-$h/2,11,$h);$ink.Dispose();$mat.Dispose();$p.Dispose();$g.Restore($state)
}
foreach($lang in "en","ru"){
 $dir=Join-Path $work $lang;New-Item -ItemType Directory -Path $dir|Out-Null
 for($i=0;$i -lt 48;$i++){
  $t=$i/12.0;$b=[Drawing.Bitmap]::new(960,302,[Drawing.Imaging.PixelFormat]::Format24bppRgb);$g=[Drawing.Graphics]::FromImage($b);$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias;$g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
  $g.Clear((Color 32 32 32));$g.FillRectangle([Drawing.SolidBrush]::new((Color 40 40 40)),552,0,408,302)
  $ink=Color 244 244 244;$muted=Color 176 176 176
  WriteText $g "DotWake" 40 37 58 $ink "Segoe UI Semibold"
  if($lang -eq "en"){WriteText $g "Call Dot by voice" 44 112 28 $ink;WriteText $g "A local wake phrase and a floating call panel." 44 158 17 $muted;WriteText $g "Windows x64  /  Offline wake recognition" 44 248 14 $muted}
  else{WriteText $g "Позови Dot голосом" 44 112 28 $ink;WriteText $g "Локальная фраза вызова и компактная панель." 44 158 17 $muted;WriteText $g "Windows x64  /  Локальное распознавание" 44 248 14 $muted}
  VoicePebble $g $t
  $pill=Round 622 224 212 40 20;$brush=[Drawing.SolidBrush]::new((Color 55 55 55));$g.FillPath($brush,$pill);$brush.Dispose();$pill.Dispose()
  $pen=[Drawing.Pen]::new($muted,1.8);$pen.StartCap=[Drawing.Drawing2D.LineCap]::Round;$pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
  foreach($j in 0..4){$h=[float](6+8*[Math]::Abs([Math]::Sin($j*0.84+$t*3)));$g.DrawLine($pen,638+$j*5,244-$h/2,638+$j*5,244+$h/2)};$pen.Dispose()
  WriteText $g $(if($lang -eq "en"){'Hey, Dot'}else{"«Привет, Дот»"}) 674 232 17 $ink
  $b.Save((Join-Path $dir ("{0:D3}.png" -f $i)),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$b.Dispose()
 }
 $out=Join-Path $OutputRoot $(if($lang -eq "en"){"hero.gif"}else{"hero.ru.gif"})
 & $ffmpeg -hide_banner -loglevel error -y -framerate 12 -i (Join-Path $dir "%03d.png") -filter_complex "[0:v]split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" -loop 0 $out
 if($LASTEXITCODE){throw "GIF generation failed: $lang"}
}