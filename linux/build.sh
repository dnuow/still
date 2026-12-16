#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
out="$PWD/bin/linux"
mkdir -p "$out"
${CC:-cc} -std=c11 -O2 -Wall -fPIC -shared linux/decode.c -o "$out/libstilldecode.so" -l:libjpeg.so.8 -l:libpng16.so.16 -l:libexif.so.12
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
build() {
    mcs -optimize+ -platform:x64 -target:winexe -win32icon:Still.ico \
        -r:System.Drawing -r:System.Windows.Forms -r:System.Web.Extensions \
        -r:System.IO.Compression src/*.cs linux/Linux.cs "$@"
}
build -define:LINUX -out:"$out/Still.exe"
if [ -f bin/Still-sky.jpg ]; then cp bin/Still-sky.jpg "$out/Still-sky.jpg"; fi
if [ -d vendor/fonts ]; then mkdir -p "$out/fonts"; cp vendor/fonts/* "$out/fonts/"; fi
if [ "${1:-}" = test ]; then
    build -define:LINUX,TEST -out:"$out/Still.Check.exe" tests/Check.cs
    run=$(mktemp -d "$out/verify-XXXXXX")
    echo "$run"
    (cd "$run"
     HOME="$stage" XDG_CONFIG_HOME="$stage" GSETTINGS_BACKEND=memory \
        xvfb-run -a mono "$out/Still.Check.exe" --check --shots || { cat log; exit 1; }
     test -f OK
     tail -15 log)
fi
pkg="$stage/package"
install -Dm644 "$out/Still.exe" "$pkg/usr/lib/still/Still.exe"
install -m644 "$out/libstilldecode.so" "$pkg/usr/lib/still/"
if [ -f bin/Still-sky.jpg ]; then install -m644 bin/Still-sky.jpg "$pkg/usr/lib/still/"; fi
if [ -d vendor/fonts ]; then
    mkdir -p "$pkg/usr/lib/still/fonts" "$pkg/usr/share/fonts/truetype/still"
    install -m644 vendor/fonts/*.ttf "$pkg/usr/lib/still/fonts/"
    install -m644 vendor/fonts/*.ttf "$pkg/usr/share/fonts/truetype/still/"
    install -Dm644 vendor/fonts/OFL-1.1.txt "$pkg/usr/share/doc/still/OFL-1.1.txt"
fi
install -Dm755 linux/still "$pkg/usr/bin/still"
install -Dm644 docs/mark.png "$pkg/usr/share/pixmaps/still.png"
install -Dm644 linux/still.desktop "$pkg/usr/share/applications/still.desktop"
install -Dm644 LICENSE "$pkg/usr/share/doc/still/copyright"
install -Dm644 linux/README.md "$pkg/usr/share/doc/still/README.md"
mkdir -p "$pkg/DEBIAN"
cat > "$pkg/DEBIAN/postinst" <<'EOF'
#!/bin/sh
set -e
if command -v fc-cache >/dev/null 2>&1; then
    fc-cache -f /usr/share/fonts/truetype/still >/dev/null 2>&1 || true
fi
EOF
cat > "$pkg/DEBIAN/postrm" <<'EOF'
#!/bin/sh
set -e
if command -v fc-cache >/dev/null 2>&1; then
    fc-cache -f >/dev/null 2>&1 || true
fi
EOF
chmod 755 "$pkg/DEBIAN/postinst" "$pkg/DEBIAN/postrm"
cat > "$pkg/DEBIAN/control" <<EOF
Package: still
Version: 2.4.7~linuxpreview1
Architecture: amd64
Maintainer: dnuow <213310272+dnuow@users.noreply.github.com>
Depends: libjpeg-turbo8, libpng16-16t64, libexif12, mono-runtime, libmono-system-windows-forms4.0-cil, libmono-system-web-extensions4.0-cil, libmono-system-io-compression4.0-cil, libgdiplus, libwebp7, fonts-liberation2, xdg-utils, libglib2.0-bin
Recommends: fonts-ibm-plex, fonts-noto-cjk
Description: Still image viewer, gallery and copy editor
EOF
dpkg-deb --root-owner-group --build "$pkg" "$out/Still-Linux-amd64.deb"
