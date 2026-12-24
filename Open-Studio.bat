@echo off
setlocal
if not defined UNITY_EDITOR set "UNITY_EDITOR=%ProgramFiles%\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
if not exist "%UNITY_EDITOR%" (
  echo Open NaRoomLab in Unity Hub or set UNITY_EDITOR to your Unity.exe path.
  pause
  exit /b 1
)
start "" "%UNITY_EDITOR%" -projectPath "%~dp0NaRoomLab" -executeMethod NaRoom.NaRoomWindow.LaunchStudio
