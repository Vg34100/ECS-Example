@echo off
rem Builds the itch.io zip of VECTOR (no upload). tools\release-itch.cmd [-Demo] [-OutDir A:\tmp\vector-release] [-SkipSmoke]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release-itch.ps1" %*
