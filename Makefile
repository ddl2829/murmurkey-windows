DOTNET := /mnt/c/Program Files/dotnet/dotnet.exe
CONFIGURATION := Release
DIST_DIR := dist
PUBLISH_DIR := $(DIST_DIR)
PUBLISH_DIR_WIN := $(shell wslpath -w "$(CURDIR)/$(PUBLISH_DIR)")

.PHONY: restore build publish install clean help

help:
	@printf '%s\n' \
	'Available targets:' \
	'  make restore  - Restore NuGet packages with Windows dotnet' \
	'  make build    - Publish, install to %LocalAppData%\MurmurKey\App, and restart the app' \
	'  make publish  - Alias for make build' \
	'  make install  - Alias for make build' \
	'  make clean    - Remove build outputs'

restore:
	"$(DOTNET)" restore

build: restore
	"$(DOTNET)" publish -c $(CONFIGURATION) -o "$(PUBLISH_DIR_WIN)"

publish: build

# Publishing installs and restarts the app (see the InstallAndRestartAfterPublish target).
install: publish

clean:
	"$(DOTNET)" clean
	rm -rf "$(DIST_DIR)"
