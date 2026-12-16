@echo off
dotnet publish -c Release -r android-arm64 -p:AndroidPackageFormat=apk -o "%~dp0apk_out" && start "" "%~dp0apk_out" || pause