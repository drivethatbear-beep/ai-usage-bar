@echo off
rem Windows launcher for the bear-nas recipe (orca.yaml). The logic lives in bear-nas-create.mjs.
node "%~dp0bear-nas-create.mjs" %*
exit /b %ERRORLEVEL%
