@echo off
rem Unattended playtest: the game plays itself in a hidden window, muted, with sandboxed saves,
rem and records its own frames. Your keyboard and mouse stay yours.
rem   tools\playtest.cmd <name> [seconds=30] [bot=default|passive|reckless] [config=vector] [extra flags, e.g. --show or --scenario spawn:Sweeper+Shielder/every:6/primary:BurstShot]
rem Output: %ECS_PLAYTEST_DIR%\<name>\<name>.mp4 + playtest-log.txt + stdout.txt  (default dir A:\tmp\ecs-playtest)
setlocal
set NAME=%~1
if "%NAME%"=="" set NAME=run
set SECONDS=%~2
if "%SECONDS%"=="" set SECONDS=30
set BOT=%~3
if "%BOT%"=="" set BOT=default
set CONFIG=%~4
if "%CONFIG%"=="" set CONFIG=vector
if "%ECS_PLAYTEST_DIR%"=="" set ECS_PLAYTEST_DIR=A:\tmp\ecs-playtest
if "%ECS_FFMPEG%"=="" if exist "C:\Program Files\PySceneDetect\ffmpeg.exe" set ECS_FFMPEG=C:\Program Files\PySceneDetect\ffmpeg.exe
set OUT=%ECS_PLAYTEST_DIR%\%NAME%
if not exist "%OUT%" mkdir "%OUT%"
cd /d "%~dp0..\bin\Debug\net6.0"
ECS-Base.exe %CONFIG% --record "%OUT%\%NAME%.mp4" --seconds %SECONDS% --bot %BOT% %5 %6 %7 %8 %9 > "%OUT%\stdout.txt" 2>&1
echo playtest %NAME%: exit %ERRORLEVEL% -> %OUT%
