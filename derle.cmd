@echo off
if not "%1"=="min" (start "" /min "%~f0" min & exit /b)
cd /d "%~dp0"
echo RUNNING > _cikti\build.log
dotnet build src\FiratERP.Desktop\FiratERP.Desktop.csproj -v:quiet -nologo -clp:NoSummary > _cikti\build.tmp 2>&1
echo EXITCODE=%ERRORLEVEL% >> _cikti\build.tmp
move /y _cikti\build.tmp _cikti\build.log > nul
if exist src\FiratERP.Desktop\bin\Debug\net8.0-windows\FiratERP.exe src\FiratERP.Desktop\bin\Debug\net8.0-windows\FiratERP.exe --smoke
exit
