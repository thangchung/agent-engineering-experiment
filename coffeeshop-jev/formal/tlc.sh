#!/bin/sh
# Run TLC (pinned 1.7.4) on one spec+config. Usage: formal/tlc.sh SPEC.tla CONFIG.cfg [extra TLC args]
# Needs mise (installs nothing itself: run `mise install` once) or TLA2TOOLS=/path/tla2tools.jar and JAVA=/path/java.
set -e
spec=$1; cfg=$2; shift 2
jar=${TLA2TOOLS:-$(mise where http:tla2tools)/tla2tools.jar}
java=${JAVA:-$(mise which java --tool java@temurin-25)}
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
cd "$(dirname "$spec")"
exec "$java" -XX:+UseParallelGC -cp "$jar" tlc2.TLC -workers 1 -metadir "$work" -config "$cfg" "$@" "$(basename "$spec")"
