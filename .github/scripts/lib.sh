# Shared by the deploy scripts. Source it, don't run it.

# Adds a line to the run's summary page (or the terminal when run locally).
summary() {
  echo "$*" >> "${GITHUB_STEP_SUMMARY:-/dev/stdout}"
}

notice() {
  echo "::notice title=$1::$2"
  summary "### $1"
  summary "$2"
}

warn() {
  echo "::warning title=$1::$2"
  summary "### $1"
  summary "$2"
}

fail() {
  echo "::error title=$1::$2"
  summary "### $1"
  summary "$2"
  exit 1
}
