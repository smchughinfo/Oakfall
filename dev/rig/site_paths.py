"""Where the Oakfall website data lives. The website is deployed from the
private 'vibes' repo, so rig scripts that read or write site data need its
location: set VIBES_DIR to that repo's folder."""
import os
from pathlib import Path

def site_dir() -> Path:
    v = os.environ.get("VIBES_DIR")
    if not v:
        raise RuntimeError("Set VIBES_DIR to the vibes repo folder (it holds static/old-oak-fell).")
    return Path(v) / "static" / "old-oak-fell"
