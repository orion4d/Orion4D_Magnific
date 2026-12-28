"""Install the locked Windows runtime with the embedded interpreter."""
import threading
import concurrent.futures, hashlib, json, os, subprocess, sys, tarfile, zipfile, shutil
from pathlib import Path
from urllib.parse import unquote
assets = json.loads(Path(__file__).with_name("direct.json").read_text(encoding="utf-8-sig"))
cache = Path(sys.argv[1]).resolve()
offline = "--offline" in sys.argv

def progress():
    while True:
        try:
            if installing.is_set():
                count = sum(1 for _ in site.glob("*.dist-info"))
                print(f"Installation en cours : {count}/{len(wheels)} paquets installes",flush=True)
            else:
                size = sum(p.stat().st_size for p in cache.iterdir() if p.is_file())
                print(f"Cache : {size/1e9:.2f} Go - telechargement et verification en cours",flush=True)
        except OSError:
            pass  # A completed download may have just been renamed.
        if stop.wait(10):
            return

def fetch(item):
    key, (url, digest) = item
    path = cache / unquote(url.rsplit("/", 1)[1])
    if not path.exists():
        if offline:
            raise RuntimeError(f"Fichier absent : {path}")
        tmp = path.with_suffix(path.suffix + ".part")
        print("Telechargement", key, flush=True)
        subprocess.run(["curl.exe","-q","--proto","=https","--proto-redir","=https",
                        "-fsSL","--retry","3","--connect-timeout","30","-C","-","-o",str(tmp),url],check=True)
    else:
        tmp = path
    with tmp.open("rb") as f:
        actual = hashlib.file_digest(f, "sha256" if len(digest)==64 else "sha512").hexdigest()
    if digest != actual:
        raise RuntimeError(f"Empreinte invalide. Deplacez ce fichier avant de relancer : {tmp}")
    if tmp != path:
        tmp.rename(path)
    return path

if __name__ == "__main__":
    installing = threading.Event()
    stop = threading.Event()
    threading.Thread(target=progress,daemon=True).start()
    with concurrent.futures.ThreadPoolExecutor(5) as pool:
        files = dict(zip(assets, pool.map(fetch, assets.items())))
    print("Telechargements verifies.",flush=True)

    if "--install" not in sys.argv:
        sys.exit(0)
    root = Path(sys.executable).resolve().parent
    if root.name != "python" or not (root/"python313._pth").is_file():
        raise RuntimeError("Python embarque requis")
    site = root/"Lib/site-packages"
    site.mkdir(parents=True, exist_ok=True)
    for runtime in ("netcore","dotnet"):
        with zipfile.ZipFile(files[runtime]) as package:
            package.extractall(root.parent/"dotnet")
    # Pure Python modules without a compatible wheel. Never execute setup.py.
    for key, prefix in {"antlr4-python3-runtime":"src/antlr4", "filterpy":"filterpy",
                        "iopath":"iopath", "sam2":"sam2"}.items():
        tmp = root.parent/"sources"/key
        if zipfile.is_zipfile(files[key]):
            with zipfile.ZipFile(files[key]) as z:
                z.extractall(tmp)
        else:
            with tarfile.open(files[key]) as z:
                z.extractall(tmp,filter="data")
        base, = tmp.iterdir()
        target = site/Path(prefix).name
        shutil.copytree(base/prefix,target)
        for notice in base.glob("LICENSE*"):
            shutil.copy2(notice,target/notice.name)
        assert (target/"__init__.py").exists()
        shutil.rmtree(tmp)
    (root.parent/"sources").rmdir()
    # Use pip only as a local wheel installer. No index, subprocess build or system install.
    sys.path.insert(0,str(files.pop("pip")))
    os.environ["PIP_CONFIG_FILE"] = os.devnull
    from pip._internal.cli.main import main
    wheels = [str(p) for p in files.values() if p.suffix == ".whl"]
    print("Installation de",len(wheels),"paquets locaux ...",flush=True)
    installing.set()
    if main(["--quiet","--isolated","--disable-pip-version-check","install","--no-index","--no-cache-dir",
             "--no-compile","--no-deps","--ignore-installed","--no-warn-script-location",
             "--prefix",str(root),*wheels]):
        raise RuntimeError("Echec de pip")
    stop.set()
    shutil.copy2(site/"pywin32_system32/pywintypes313.dll",root)
