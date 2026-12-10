@echo off
rem Blender（画面なし）で、車の形と絵を作り直す（Unity の外。読み込みと Prefab は Unity のメニュー「PixelCity > 車 > Blenderで作る」）
rem 使い方（PixelCityLab のフォルダから）：Pipeline\blender\build.cmd box ^| sedan ^| sport
setlocal
set BLENDER=C:\Program Files\Blender Foundation\Blender 5.2\blender.exe
set ROOT=%~dp0..\..
if "%1"=="box"   set SCRIPT=box_test.py& set NAME=BoxTest_B
if "%1"=="sedan" set SCRIPT=car_sedan.py& set NAME=Car01_B
if "%1"=="sport" set SCRIPT=car_sport.py& set NAME=Sport01_B
if "%SCRIPT%"=="" (echo usage: build.cmd box^|sedan^|sport & exit /b 1)
"%BLENDER%" --background --factory-startup --python "%~dp0%SCRIPT%" -- --fbx "%ROOT%\Assets\PixelCity\Art\Models\Vehicles\Blender\%NAME%.fbx" --texdir "%ROOT%\Assets\PixelCity\Art\Textures\Vehicles\Blender" --name %NAME% --report "%ROOT%\Pipeline\blender\out\%NAME%_report.json" --stagedir "%ROOT%\Pipeline\blender\out"
