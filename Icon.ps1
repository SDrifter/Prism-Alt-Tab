# Prism's folded panes, rendered at each target icon size.
function New-PrismIcon([string]$Path) {
    Add-Type -AssemblyName System.Drawing
    $file=[IO.MemoryStream]::new()
    $out=[IO.BinaryWriter]::new($file)
    $sizes=16,20,24,32,40,48,64,128,256
    $out.Write([UInt16]0);$out.Write([UInt16]1);$out.Write([UInt16]$sizes.Length)
    $offset=6+16*$sizes.Length
    $frames=[Collections.Generic.List[byte[]]]::new()
    foreach($s in $sizes) {
        $img=[Drawing.Bitmap]::new($s,$s)
        $g=[Drawing.Graphics]::FromImage($img)
        $g.SmoothingMode='AntiAlias'
        $g.ScaleTransform($s/64.0,$s/64.0)
        $body=[Drawing.Drawing2D.GraphicsPath]::new()
        $body.AddArc(1,1,30,30,180,90); $body.AddArc(33,1,30,30,270,90)
        $body.AddArc(33,33,30,30,0,90); $body.AddArc(1,33,30,30,90,90);$body.CloseFigure()
        $fill=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(10,4),[Drawing.Point]::new(48,61),[Drawing.Color]::FromArgb(47,42,83),[Drawing.Color]::FromArgb(15,14,38))
        $g.FillPath($fill,$body)
        $cuts=@(
            @('#A0FFEA','#27BAFF', 9,22, 29,10, 29,39, 9,51),
            @('#77DEFF','#8766FF', 29,10, 46,21, 46,51, 29,39),
            @('#FFC093','#FF5FAB', 55,13, 55,42, 35,54, 35,25),
            @('#FFE1F6','#B491FF', 35,25, 46,18, 46,47, 35,54)
        )
        foreach($cut in $cuts){
            $points=[Drawing.Point[]]@(for($j=2;$j -lt $cut.Length;$j+=2){
                [Drawing.Point]::new($cut[$j],$cut[$j+1])
            })
            $facet=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,9),[Drawing.Point]::new(0,55),
                [Drawing.ColorTranslator]::FromHtml($cut[0]),[Drawing.ColorTranslator]::FromHtml($cut[1]))
            $g.FillPolygon($facet,$points)
            $facet.Dispose()
        }
        $m=[IO.MemoryStream]::new()
        $img.Save($m,[Drawing.Imaging.ImageFormat]::Png)
        $array=$m.ToArray()
        $frames.Add($array)
        foreach($n in @(($s%256),($s%256),0,0)){$out.Write([byte]$n)}
        $out.Write([UInt16]1);$out.Write([UInt16]32)
        $out.Write([int]$array.Length);$out.Write([int]$offset)
        $offset+=$array.Length
        $m.Dispose();$fill.Dispose();$body.Dispose();$g.Dispose();$img.Dispose()
    }
    foreach($frame in $frames){$out.Write([byte[]]$frame)}
    [IO.File]::WriteAllBytes($Path,$file.ToArray())
    $out.Dispose();$file.Dispose()
}
