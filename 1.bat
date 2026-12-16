@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion

cd /d "%~dp0"

where git >nul 2>nul
if errorlevel 1 (
    echo [错误] 未检测到 git 命令，请先安装 Git 并加入环境变量。
    pause
    exit /b 1
)

for /f "delims=" %%i in ('git rev-parse --show-toplevel 2^>nul') do set "REPO_ROOT=%%i"
if not defined REPO_ROOT (
    echo [错误] 当前目录 "%cd%" 不在任何 Git 仓库内。
    pause
    exit /b 1
)

cd /d "%REPO_ROOT%"
echo 当前项目根目录: "%REPO_ROOT%"

for /f "delims=" %%b in ('git symbolic-ref --short HEAD 2^>nul') do set "BRANCH=%%b"
if not defined BRANCH (
    echo [提示] 当前处于分离头指针状态，请先切换到目标分支。
    pause
    exit /b 1
)
echo 当前分支: %BRANCH%

git status --porcelain >nul 2>nul
set "CHANGES="
for /f %%c in ('git status --porcelain 2^>nul') do set "CHANGES=1"

if not defined CHANGES (
    echo [提示] 工作区没有新的改动，直接检查远程推送状态...
    git push origin "%BRANCH%"
    if errorlevel 1 (
        echo [错误] 推送失败，请检查网络或远程仓库权限。
        pause
        exit /b 1
    )
    echo [完成] 已与远程分支 "%BRANCH%" 同步。
    pause
    exit /b 0
)

set "MSG="
set /p "MSG=请输入提交说明（直接回车使用默认时间戳）: "
if "!MSG!"=="" (
    set "MSG=chore: update %date% %time%"
)

git add -A
if errorlevel 1 (
    echo [错误] git add 失败。
    pause
    exit /b 1
)

git commit -m "!MSG!"
if errorlevel 1 (
    echo [错误] git commit 失败。
    pause
    exit /b 1
)

git rev-parse --abbrev-ref --symbolic-full-name @{u} >nul 2>nul
if errorlevel 1 (
    echo 当前分支尚未关联上游，正在推送并设置上游 origin/%BRANCH%...
    git push -u origin "%BRANCH%"
) else (
    echo 正在推送到远程 origin/%BRANCH%...
    git push
)

if errorlevel 1 (
    echo [错误] git push 失败，请检查冲突或网络状态。
    pause
    exit /b 1
)

echo [完成] 已一键提交并推送到 %BRANCH% 🎉
pause
exit /b 0