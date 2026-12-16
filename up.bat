@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion

set "PROJECT_ROOT=D:\SkeuoPlayer"
set "REMOTE_URL=https://github.com/likedgh1314-create/SkeuoPlayer-for-android.git"
set "GIT_CMD=C:\Program Files\Git\cmd"
set "GIT_BIN=C:\Program Files\Git\bin"

if exist "%GIT_CMD%" echo ";%PATH%;" | findstr /i /c:";%GIT_CMD%;" >nul || set "PATH=%PATH%;%GIT_CMD%"
if exist "%GIT_BIN%" echo ";%PATH%;" | findstr /i /c:";%GIT_BIN%;" >nul || set "PATH=%PATH%;%GIT_BIN%"

if not exist "%PROJECT_ROOT%" (
    echo [错误] 目录不存在: "%PROJECT_ROOT%"
    pause
    exit /b 1
)

cd /d "%PROJECT_ROOT%"

where git >nul 2>nul
if errorlevel 1 (
    echo [错误] 仍未检测到 git，请检查 Git 安装路径。
    pause
    exit /b 1
)

if not exist ".git" (
    echo [1/5] 初始化本地仓库并切到 main 分支...
    git init
    git branch -M main
)

git remote get-url origin >nul 2>nul
if errorlevel 1 (
    echo [2/5] 绑定远程仓库 origin: %REMOTE_URL%
    git remote add origin "%REMOTE_URL%"
) else (
    echo [2/5] 校准远程仓库 origin 为: %REMOTE_URL%
    git remote set-url origin "%REMOTE_URL%"
)

for /f "delims=" %%b in ('git symbolic-ref --short HEAD 2^>nul') do set "BRANCH=%%b"
if not defined BRANCH (
    set "BRANCH=main"
    git checkout -B main
)

echo [3/5] 暂存文件并剔除 apk_out 编译产物...
git add -A
git reset -- "SkeuoPlayer.Android/apk_out" "apk_out" >nul 2>nul

git diff --cached --quiet
if not errorlevel 1 (
    echo [提示] 暂存区没有新的代码改动，尝试直接推送当前分支 "%BRANCH%"...
    git push -u origin "%BRANCH%"
    if errorlevel 1 (
        echo [错误] 推送失败，请检查 GitHub 登录凭证、网络或远端分支状态。
        pause
        exit /b 1
    )
    echo [完成] 已同步到 %REMOTE_URL% （分支: %BRANCH%）🎉
    pause
    exit /b 0
)

set "MSG="
set /p "MSG=请输入提交说明（直接回车自动生成）: "
if "!MSG!"=="" (
    set "MSG=feat: sync SkeuoPlayer updates (%date% %time%)"
)

echo [4/5] 正在提交到本地仓库...
git commit -m "!MSG!"
if errorlevel 1 (
    echo [错误] git commit 失败，请检查上方输出。
    pause
    exit /b 1
)

echo [5/5] 正在推送到 GitHub (%REMOTE_URL%)...
git push -u origin "%BRANCH%"
if errorlevel 1 (
    echo [注意] 首次推送失败，若远程仓库已有初始提交（如 README），可先执行:
    echo   git pull --rebase origin %BRANCH%
    echo   git push -u origin %BRANCH%
    pause
    exit /b 1
)

echo.
echo [完成] 源码已成功提交并推送到 %REMOTE_URL% （分支: %BRANCH%）🎉🚀
pause
exit /b 0