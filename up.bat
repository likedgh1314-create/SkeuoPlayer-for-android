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
    echo [错误] 未检测到 git，请检查 Git 安装路径。
    pause
    exit /b 1
)

if not exist ".git" (
    echo [1/6] 初始化本地仓库并切到 main 分支...
    git init
    git branch -M main
)

git remote get-url origin >nul 2>nul
if errorlevel 1 (
    echo [2/6] 绑定远程仓库 origin: %REMOTE_URL%
    git remote add origin "%REMOTE_URL%"
) else (
    echo [2/6] 校准远程仓库 origin 为: %REMOTE_URL%
    git remote set-url origin "%REMOTE_URL%"
)

for /f "delims=" %%b in ('git symbolic-ref --short HEAD 2^>nul') do set "BRANCH=%%b"
if not defined BRANCH (
    set "BRANCH=main"
    git checkout -B main
)

echo [3/6] 暂存源码文件并剔除 apk_out 编译产物...
git add -A
git reset -- "SkeuoPlayer.Android/apk_out" "apk_out" >nul 2>nul

git diff --cached --quiet
if errorlevel 1 (
    set "MSG="
    set /p "MSG=请输入提交说明（直接回车自动生成）: "
    if "!MSG!"=="" (
        set "MSG=feat: sync SkeuoPlayer updates (%date% %time%)"
    )

    echo [4/6] 正在提交到本地仓库...
    git commit -m "!MSG!"
    if errorlevel 1 (
        echo [错误] git commit 失败，请检查上方输出。
        pause
        exit /b 1
    )
) else (
    echo [4/6] 暂无新的本地改动需要提交，直接进入同步与推送...
)

echo [5/6] 正在拉取远端最新提交并变基对齐...
git pull --rebase --autostash origin "%BRANCH%"
if errorlevel 1 (
    echo 尝试兼容远端独立历史记录合并...
    git rebase --abort >nul 2>nul
    git pull --no-rebase --allow-unrelated-histories origin "%BRANCH%"
    if errorlevel 1 (
        echo [注意] 合并或变基时遇到冲突，请手动解决冲突后再运行脚本。
        git status -s
        pause
        exit /b 1
    )
)

echo [6/6] 正在推送到 GitHub (%REMOTE_URL%)...
git push -u origin "%BRANCH%"
if errorlevel 1 (
    echo [错误] git push 失败，请检查 GitHub 登录状态、网络或分支权限。
    pause
    exit /b 1
)

echo.
echo [完成] 已同步远端并将源码成功推送到 %REMOTE_URL% （分支: %BRANCH%）🎉🚀
pause
exit /b 0