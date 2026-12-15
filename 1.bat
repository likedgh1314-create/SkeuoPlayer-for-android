@echo off
chcp 65001 >nul
cd /d "%~dp0"

echo ==========================================
echo    SkeuoPlayer Auto Push (Keep README.md)
echo ==========================================
echo.

:: 1. 自动查找 git.exe 并补入当前会话 PATH
where git >nul 2>nul
if errorlevel 1 (
    if exist "C:\Program Files\Git\cmd\git.exe" set "PATH=%PATH%;C:\Program Files\Git\cmd"
    if exist "C:\Program Files (x86)\Git\cmd\git.exe" set "PATH=%PATH%;C:\Program Files (x86)\Git\cmd"
    if exist "%LocalAppData%\Programs\Git\cmd\git.exe" set "PATH=%PATH%;%LocalAppData%\Programs\Git\cmd"
)

where git >nul 2>nul
if errorlevel 1 (
    echo [ERROR] git not found. Please install Git for Windows first.
    pause
    exit /b
)

:: 2. 检查当前目录是否有 .git
if not exist ".git" (
    echo [ERROR] .git folder not found in project root.
    pause
    exit /b
)

:: 3. 自动获取当前分支名称
for /f "delims=" %%i in ('git branch --show-current') do set BRANCH=%%i
if "%BRANCH%"=="" set BRANCH=main
echo [INFO] Branch: %BRANCH%

:: 4. 输入提交说明
set /p COMMIT_MSG="Commit message (Enter for default 'Update full source code'): "
if "%COMMIT_MSG%"=="" set COMMIT_MSG=Update full source code

echo.
echo [1/6] Fetching remote latest state...
git fetch origin

echo [2/6] Aligning commit base to origin/%BRANCH% (keeping local files)...
git reset --soft origin/%BRANCH%

echo [3/6] Staging full source code...
git add -A
git reset -q -- bin obj */bin */obj 2>nul

echo [4/6] Restoring remote README.md...
git checkout origin/%BRANCH% -- README.md 2>nul

echo [5/6] Committing changes...
git commit -m "%COMMIT_MSG%"

echo [6/6] Pushing to origin/%BRANCH%...
git push origin %BRANCH%

echo.
if errorlevel 1 (
    echo [FAILED] Push failed. Check messages above.
) else (
    echo [DONE] Full code pushed and README.md preserved! 🎉
)
echo.
pause