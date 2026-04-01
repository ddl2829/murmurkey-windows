DOTNET := /mnt/c/Program Files/dotnet/dotnet.exe
CONFIGURATION := Release
DIST_DIR := dist
PUBLISH_DIR := $(DIST_DIR)
PUBLISH_EXE := $(PUBLISH_DIR)/WindowsPtt.exe
PUBLISH_DIR_WIN := $(shell wslpath -w "$(CURDIR)/$(PUBLISH_DIR)")
PUBLISH_EXE_WIN := $(shell wslpath -w "$(CURDIR)/$(PUBLISH_EXE)")

.PHONY: restore build publish install clean help

help:
	@printf '%s\n' \
	'Available targets:' \
	'  make restore  - Restore NuGet packages with Windows dotnet' \
	'  make build    - Publish the single-file Windows executable' \
	'  make publish  - Alias for make build' \
	'  make install  - Copy the published exe to %LocalAppData%\WindowsPtt\App' \
	'  make clean    - Remove build outputs'

restore:
	"$(DOTNET)" restore

build: restore
	"$(DOTNET)" publish -c $(CONFIGURATION) -o "$(PUBLISH_DIR_WIN)"

publish: build

install: publish
	powershell.exe -NoProfile -Command '$$ErrorActionPreference = "Stop"; $$dest = Join-Path $$env:LOCALAPPDATA "WindowsPtt\App"; New-Item -ItemType Directory -Force -Path $$dest | Out-Null; Copy-Item "$(PUBLISH_EXE_WIN)" -Destination ($$dest + "\WindowsPtt.exe") -Force; Write-Output ("Installed to " + $$dest + "\WindowsPtt.exe")'

clean:
	"$(DOTNET)" clean
	rm -rf "$(DIST_DIR)"
