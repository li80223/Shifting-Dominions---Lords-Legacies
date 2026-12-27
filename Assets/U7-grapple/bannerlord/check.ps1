#requires -Version 7.3
# Run in a separate pwsh process. Uses cached packages and installed managed UI libraries.
$ErrorActionPreference = 'Stop'
$game = $env:GameFolder
if (!$game) {
    $game = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Steam\steamapps\common\Mount & Blade II Bannerlord'
}
$env:GameFolder = $game
$bin = "$game\bin\Win64_Shipping_Client"
$version = ([xml](Get-Content "$game\Modules\Native\SubModule.xml" -Raw)).Module.Version.value
Write-Output "Testing Bannerlord $version offline"
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
dotnet restore "$PSScriptRoot\U7.csproj" --source $cache
if ($LASTEXITCODE) { throw 'Local restore failed. Check cached NETStandard.Library.' }
dotnet build "$PSScriptRoot\U7.csproj" -c Release --no-restore
if ($LASTEXITCODE) { throw 'Build failed' }

foreach ($lib in 'Library','DotNet','Engine','TwoDimension','InputSystem','GauntletUI','GauntletUI.Data',
                  'GauntletUI.PrefabSystem','Engine.GauntletUI','ScreenSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin\TaleWorlds.$lib.dll")
}
[void][Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.0\U7.dll")
function Assert-Hud($condition, $reason) { if (!$condition) { throw $reason } }

# Exercise real layout and bindings without initializing the native renderer or reading live controls.
Add-Type -TypeDefinition @"
using System;
using System.Reflection;
public class Offscreen : DispatchProxy {
    protected override object Invoke(MethodInfo method, object[] args) {
        if (method.Name == "get_Width" || method.Name == "get_ReferenceWidth") return 1920f;
        if (method.Name == "get_Height" || method.Name == "get_ReferenceHeight") return 1080f;
        Type t = method.ReturnType;
        return t == typeof(void) || !t.IsValueType ? null : Activator.CreateInstance(t);
    }
}
"@
function New-StandIn([type] $type) { [Reflection.DispatchProxy]::Create($type,[Offscreen]) }
$depot=[TaleWorlds.Library.ResourceDepot]::new()
$depot.AddLocation("$game\","GUI\GauntletUI\")
$depot.AddLocation("$game\Modules\Native\","GUI\")
$depot.CollectResources()
$platform=New-StandIn ([TaleWorlds.TwoDimension.ITwoDimensionPlatform])
$resources=New-StandIn ([TaleWorlds.TwoDimension.ITwoDimensionResourceContext])
$inputs=New-StandIn ([TaleWorlds.InputSystem.IInputContext])
[TaleWorlds.InputSystem.Input]::Initialize((New-StandIn ([TaleWorlds.InputSystem.IInputManager])), $inputs)
$td=[TaleWorlds.TwoDimension.TwoDimensionContext]::new($platform,$resources,$depot)
$sprites=[TaleWorlds.TwoDimension.SpriteData]::new('SpriteData')
$sprites.Load($depot)
Assert-Hud ($sprites.SpriteExists('BlankWhiteSquare_9')) 'Missing stock sprite'
$fonts=[TaleWorlds.GauntletUI.FontFactory]::new($depot)
$fonts.LoadAllFonts($sprites)
$fonts.LoadLocalizationValues("$game\Modules\Native\GUI\Fonts\NativeLanguages.xml")
$fonts.OnLanguageChange('English')
Assert-Hud ($null -ne $fonts.DefaultFont) 'Missing default font'
$brushes=[TaleWorlds.GauntletUI.BrushFactory]::new($depot,'Brushes',$sprites,$fonts)
$brushes.Initialize()
$ctx=[TaleWorlds.GauntletUI.UIContext]::new($td,$inputs,$sprites,$fonts,$brushes)
[TaleWorlds.GauntletUI.WidgetInfo]::Refresh()
[TaleWorlds.GauntletUI.GamepadNavigation.GauntletGamepadNavigationManager]::Initialize()
$ctx.Initialize()
$ctx.InitializeGamepadNavigation([EmptyGamepadNavigationContext]::new())

$factory = [TaleWorlds.GauntletUI.PrefabSystem.WidgetFactory]::new($depot,'Prefabs')
$factory.WidgetAttributeContext.RegisterValueType([TaleWorlds.GauntletUI.Data.WidgetAttributeValueTypeBinding]::new())
$factory.PrefabExtensionContext.AddExtension([TaleWorlds.GauntletUI.Data.PrefabDatabindingExtension]::new())
$factory.Initialize([Collections.Generic.List[string]]::new())
$name = [Overhaul.GrappleUI.GrappleHudVM]::Movie
$factory.AddCustomType($name,"$PSScriptRoot\GUI\Prefabs\")
$vm = [Overhaul.GrappleUI.GrappleHudVM]::new()
$movie = [TaleWorlds.GauntletUI.Data.GauntletMovie]::Load($ctx,$factory,$name,$vm,$true,$false)
Assert-Hud $movie.IsLoaded 'Movie failed to load'
$widgets = @{}
$all = $movie.RootWidget.GetAllChildrenAndThisRecursive()
foreach ($widget in $all) {
    Assert-Hud $widget.DoNotAcceptEvents "Interactive HUD widget $($widget.Id)"
    if ($widget.Id) { $widgets.Add($widget.Id,$widget) }
}
function Update-Hud {
    $movie.Update()
    $ctx.Update(0.016)
    $ctx.LateUpdate(0.016)
}
function Assert-Point($widget, $direction, $radius) {
    $angle = $direction * [Math]::PI / 4
    Assert-Hud ([Math]::Abs($widget.PositionXOffset - $radius * [Math]::Sin($angle)) -lt 0.01) "$($widget.Id) X at $direction"
    Assert-Hud ([Math]::Abs($widget.PositionYOffset + $radius * [Math]::Cos($angle)) -lt 0.01) "$($widget.Id) Y at $direction"
}
Update-Hud
Assert-Hud (!$widgets.Grapple.IsVisible) 'HUD started visible'
foreach ($i in 0..7) {
    $vm.Show($false,0,1,$i,(($i+2)%8),(($i+5)%8),'CONTEST','No attacks','MOUSE','WASD')
    Update-Hud
    Assert-Hud ($widgets.Grapple.IsVisible -and $widgets.Directions.IsVisible) 'Opening hidden'
    Assert-Hud ($widgets.Arrow.IsVisible -and $widgets.Mouse.IsVisible -and $widgets.Escape.IsVisible) 'Direction hidden'
    Assert-Point $widgets.Tip $i 32
    Assert-Point $widgets.End $i 8
    Assert-Point $widgets.Mouse (($i+2)%8) 46
    Assert-Point $widgets.Escape (($i+5)%8) 46
}
Assert-Hud ($widgets.Tip.Sprite.Name -eq 'BlankWhiteSquare_9') 'Arrow sprite unavailable'
Assert-Hud ($widgets.Grapple.GlobalPosition.Y + $widgets.Grapple.Size.Y -le 1080-108) 'Overlaps breath HUD at reference size'
Assert-Hud ($widgets.LeftLabel.Text -eq 'MOUSE' -and $widgets.RightLabel.Text -eq 'WASD') 'Control labels'
foreach ($value in -1.5,-0.5,0,0.5,1.5) {
    $vm.Show($false,$value,1,-1,-1,8,"Control $value",'Action','MOUSE','WASD')
    Update-Hud
    $end = 234 * [Math]::Clamp([double]$value,-1.0,1.0)
    Assert-Hud ($widgets.Title.Text -eq "Control $value" -and $widgets.Hint.Text -eq 'Action') 'Prompt'
    Assert-Hud (!$widgets.Arrow.IsVisible -and !$widgets.Mouse.IsVisible -and !$widgets.Escape.IsVisible) 'Neutral input'
    Assert-Hud ($widgets.Leading.IsVisible -eq ($value -gt 0) -and $widgets.Trailing.IsVisible -eq ($value -lt 0)) 'Wrong leader'
    Assert-Hud ($widgets.Needle.PositionXOffset -eq $end) 'Score pointer'
    $bar = if ($value -lt 0) { $widgets.Trailing } else { $widgets.Leading }
    Assert-Hud ($bar.SuggestedWidth -eq [Math]::Abs($end) -and $bar.PositionXOffset -eq $end/2) 'Control fill'
}
foreach ($stamina in 1,0.25,0) {
    $vm.Show($true,0,$stamina,0,0,0,'MOUNT','Attack or exit','','')
    Update-Hud
    Assert-Hud (!$widgets.Directions.IsVisible -and $widgets.Mounted.IsVisible -and !$widgets.Leading.IsVisible) 'Mount mode'
    Assert-Hud ($widgets.Mounted.SuggestedWidth -eq 468*$stamina -and $widgets.Needle.PositionXOffset -eq 468*$stamina-234) 'Stamina'
}
$vm.Hide()
Update-Hud
Assert-Hud (!$widgets.Grapple.IsVisible) 'HUD stayed visible'
$vm.Show($false,-1,0,0,1,2,'CONTEST','No attacks','MOUSE','WASD')
Update-Hud
Assert-Hud ($widgets.Trailing.IsVisible -and $widgets.Directions.IsVisible -and !$widgets.Mounted.IsVisible) 'Reopening'
$movie.Release()
Assert-Hud $movie.IsReleased 'Movie release'
$vm.OnFinalize()
$ctx.OnFinalize()
Write-Output "PASS $name ($($all.Count) widgets), directions, control, stamina, hide, reopen and release."
