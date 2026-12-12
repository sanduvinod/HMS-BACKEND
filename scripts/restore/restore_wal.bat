@echo off
rem restore_command helper for the SCRATCH PITR rehearsal: %1 = WAL file name (%f), %2 = destination path (%p)
copy "E:\newfolder_new\hms-backend\.tools\arch_s\%~1" "%~2" > nul
exit /b %errorlevel%
