@echo off
REM Quick comparison script for Windows - JSON Serialization Demos

echo.
echo ========================================
echo   JIT vs AOT vs R2R Comparison
echo   JSON Serialization Benchmarks
echo ========================================
echo.

echo Building all projects...
echo.

dotnet publish JsonSerializationJIT -c Release --nologo
dotnet publish JsonSerializationR2R -c Release -r win-x64 --nologo
dotnet publish JsonSerializationAOT -c Release -r win-x64 --nologo

echo.
echo ========================================
echo   Running JIT Demo
echo ========================================
echo.
JsonSerializationJIT\bin\Release\net9.0\publish\JsonSerializationJIT.exe --no-pause

echo.
echo ========================================
echo   Running R2R Demo
echo ========================================
echo.
JsonSerializationR2R\bin\Release\net9.0\win-x64\publish\JsonSerializationR2R.exe --no-pause

echo.
echo ========================================
echo   Running AOT Demo
echo ========================================
echo.
JsonSerializationAOT\bin\Release\net9.0\win-x64\publish\JsonSerializationAOT.exe --no-pause

echo.
echo ========================================
echo   Comparison Complete!
echo ========================================
echo.
pause
