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
 $state=$g.Save();$g.TranslateTransform(722,130);$g.RotateTransform([single](3.0*[Math]::Sin(2*[Math]::PI*$t/4)));$g.TranslateTransform(-80,-77)
 $p=[Drawing.Drawing2D.GraphicsPath]::new();$p.AddBezier(7,54,14,0,64,-13,108,0);$p.AddBezier(108,0,150,9,168,49,160,87);$p.AddBezier(160,87,154,125,117,149,71,147);$p.AddBezier(71,147,23,145,-1,107,7,54);$p.CloseFigure()
 $mat=[Drawing.Drawing2D.PathGradientBrush]::new($p);$mat.CenterPoint=[Drawing.PointF]::new(51,39);$mat.CenterColor=(Color 255 253 250);$mat.SurroundColors=@((Color 160 160 158));$g.FillPath($mat,$p)
 $eye=[Drawing.SolidBrush]::new((Color 33 33 33));$blink=[Math]::Exp(-[Math]::Pow(($t-1.6)/0.12,2));$h=[single](20-18*$blink);$g.FillEllipse($eye,53,69-$h/2,12,$h);$g.FillEllipse($eye,93,69-$h/2,12,$h)
 $eye.Dispose();$mat.Dispose();$p.Dispose();$g.Restore($state)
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
  WriteText $g "«Привет, Дот»" 674 232 17 $ink
  $b.Save((Join-Path $dir ("{0:D3}.png" -f $i)),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$b.Dispose()
 }
 $out=Join-Path $OutputRoot $(if($lang -eq "en"){"hero.gif"}else{"hero.ru.gif"})
 & $ffmpeg -hide_banner -loglevel error -y -framerate 12 -i (Join-Path $dir "%03d.png") -filter_complex "[0:v]split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" -loop 0 $out
 if($LASTEXITCODE){throw "GIF generation failed: $lang"}
}