#!/usr/bin/env python3
# Role: Starts an explicit localhost-only sample API with a new in-memory staff password.
# SQL settings are never loaded. Optional provider keys stay in the child environment.
# Generated staff credentials are printed only to this terminal, never to a file.
# --demo-shops also creates the owner of each company in sample-data/demo-shops.json and publishes its photos and portal over the local API.
import os
import argparse
import http.cookiejar
import json
import shlex
import subprocess
import time
import urllib.error
import urllib.request
import uuid
from pathlib import Path
import secrets

API = "http://localhost:5155"


class Session:
    """One signed-in owner talking to the local API with its own cookies and CSRF token."""

    def __init__(self):
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        self.token = ""

    def call(self, method, path, body=None, files=None):
        headers = {"X-CSRF-TOKEN": self.token} if method != "GET" else {}
        data = None
        if files:
            boundary = uuid.uuid4().hex
            name, content = files
            data = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{name}\"\r\n"
                    f"Content-Type: image/jpeg\r\n\r\n").encode() + content + f"\r\n--{boundary}--\r\n".encode()
            headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
        elif body is not None:
            data = json.dumps(body).encode()
            headers["Content-Type"] = "application/json"
        request = urllib.request.Request(API + path, data=data, method=method, headers=headers)
        try:
            with self.opener.open(request, timeout=60) as response:
                text = response.read()
                return response.status, json.loads(text) if text else None
        except urllib.error.HTTPError as error:
            return error.code, None

    def refresh_csrf(self):
        status, body = self.call("GET", "/api/auth/csrf")
        self.token = body["token"] if status == 200 else ""
        return status == 200


def wait_for_api(process):
    for _ in range(240):
        if process.poll() is not None:
            return False
        try:
            if Session().refresh_csrf():
                return True
        except OSError:
            pass
        time.sleep(0.5)
    return False


def seed_shop(root, slug, shop, email, password, public=False):
    """Publishes the shop's photos, today's rates and its web portal as that shop's owner. Safe to rerun.
    public=True uses the shop's publicName, so a real brand name used for a local pitch never reaches the hosted site."""
    owner = Session()
    owner.refresh_csrf()
    for _ in range(20):
        if owner.call("POST", "/api/auth/login", {"email": email, "password": password})[0] == 200:
            break
        time.sleep(0.5)
    else:
        return "owner sign-in failed"
    owner.refresh_csrf()  # the token is bound to the signed-in user
    today = time.strftime("%Y-%m-%d", time.gmtime())
    for rate in shop["rates"]:
        owner.call("POST", "/api/metal-rates", {"metalType": rate["metalType"], "purity": rate["purity"],
                                                "ratePerGram": rate["ratePerGram"], "effectiveDate": today})
    problems = []
    for photo in shop["photos"]:
        item = photo["itemId"]
        status, state = owner.call("GET", f"/api/ai/knowledge/products/{item}")
        if status == 200 and state and state.get("published"):
            continue
        status, asset = owner.call("GET", f"/api/items/{item}/image")
        if status != 200 or asset.get("state") != "ready":
            path = root / photo["image"]
            status, asset = owner.call("POST", f"/api/items/{item}/image", files=(path.name, path.read_bytes()))
            if status != 201:
                problems.append(f"item {item} photo upload returned {status}")
                continue
        revision = asset["revisionId"]
        if asset.get("qualityReview") != "approved":
            owner.call("POST", f"/api/items/{item}/image/review", {"revisionId": revision, "approve": True, "confirm": True})
        status, _ = owner.call("POST", f"/api/ai/knowledge/products/{item}/publish", {"confirm": True, "assetRevisionId": revision})
        if status not in (200, 204):
            problems.append(f"item {item} publish returned {status}")
    status, draft = owner.call("GET", f"/api/businesses/{slug}/portal/draft")
    if status != 200:
        return "; ".join(problems + [f"portal draft returned {status}"])
    name = shop.get("publicName", shop["name"]) if public else shop["name"]
    settings = {**draft["settings"], "headline": f"{name}, fine jewellery in {shop.get('places', 'our showrooms')}", **shop["portal"], "name": name,  # portal text stays brand-neutral
                "featuredItemIds": [p["itemId"] for p in shop["photos"]][:12], "visibleBranchIds": [1, 2, 3],  # the portal allows 12 featured pieces
                "showPrices": True, "tryOn": True, "bag": True, "reservations": True, "enquiries": False, "colorPreset": shop.get("colorPreset", "gold")}
    status, draft = owner.call("PUT", f"/api/businesses/{slug}/portal/draft", {"revision": draft["revision"], "settings": settings})
    if status != 200:
        return "; ".join(problems + [f"portal save returned {status}"])
    status, _ = owner.call("POST", f"/api/businesses/{slug}/portal/publish", {"revision": draft["revision"]})
    if status != 200:
        problems.append(f"portal publish returned {status}")
    return "; ".join(problems) or "ready"


def cutout_python():
    """The first Python that can run scripts/cutout-jewelry.py, so a bare python3 without numpy cannot break photo uploads."""
    for candidate in ("python3", "/opt/homebrew/bin/python3", "/usr/local/bin/python3", "/usr/bin/python3"):
        try:
            if subprocess.run([candidate, "-c", "import numpy, scipy, PIL"], capture_output=True, timeout=30).returncode == 0:
                return candidate
        except (OSError, subprocess.TimeoutExpired):
            continue
    print("Warning: no Python with numpy, scipy and Pillow found, so photo uploads will fail. Run: pip3 install numpy scipy pillow", flush=True)
    return "python3"


def main():
    parser = argparse.ArgumentParser(description="Start the isolated localhost sample API")
    parser.add_argument('--customers', action='store_true', help='Enable temporary customer sign-up for this API run')
    parser.add_argument('--demo-shops', action='store_true', help='Also create the gold company owner and publish its demo website (implies --customers)')
    parser.add_argument('--with-services', action='store_true', help='Load only Gemini/metal provider settings from root .env without printing values')
    args = parser.parse_args()
    args.customers = args.customers or args.demo_shops
    root = Path(__file__).resolve().parent.parent
    blocked = ("SQL", "CONNECTION", "SECRET", "PASSWORD", "TOKEN", "API_KEY")
    env = {key: value for key, value in os.environ.items()
           if not any(word in key.upper() for word in blocked)
           and not key.upper().startswith(("ASPNETCORE_", "KESTREL__", "SAMPLEIDENTITY__"))
           and key.upper() not in ("URLS", "HTTP_PORTS", "HTTPS_PORTS", "TRUSTED_PROXIES")}
    if args.with_services:
        allowed = {'GEMINI_API_KEY', 'GEMINI_ERP_API_KEY', 'GEMINI_CHATBOT_API_KEY', 'GEMINI_MODEL', 'GEMINI_ERP_MODEL', 'GEMINI_THINKING_LEVEL', 'METAL_RATES_API_KEY'}
        path = root / '.env'
        if path.exists():
            for line in path.read_text().splitlines():
                raw = line.strip().removeprefix('export ')
                name, separator, value = raw.partition('=')
                if separator and name.strip() in allowed:
                    parts = shlex.split(value, comments=True)
                    env[name.strip()] = ' '.join(parts)
        for name in allowed:
            if name in os.environ:
                env[name] = os.environ[name]
    if "CUTOUT_PYTHON_PATH" not in env:  # photo uploads run the cutout script, which needs numpy, scipy and Pillow
        env["CUTOUT_PYTHON_PATH"] = cutout_python()
    password = "Sample!" + secrets.token_urlsafe(24) + "9aA"
    # Not "local-sample-demo": that older folder holds the removed NB Jewel shop's published photos, keyed by item id, which would show on Joyalukkas items.
    storage = root / "backend" / "NbJewel.Api" / "App_Data" / "local-sample-joyalukkas"
    env.update({"Repository__Provider": "Sample", "ASPNETCORE_ENVIRONMENT": "Development",
                "DOTNET_ENVIRONMENT": "Development", "ASPNETCORE_URLS": "http://localhost:5155",
                "SampleIdentity__Enabled": "true", "SampleIdentity__AllowCustomers": str(args.customers).lower(), "SampleIdentity__StaffPassword": password,
                "ITEM_ASSET_STORAGE_PATH": str(storage / "assets"),
                "CORS_ORIGINS": "http://localhost:4200,http://localhost:4300"})
    owners = []
    if args.demo_shops:
        shops = json.loads((root / "sample-data" / "demo-shops.json").read_text())["shops"]
        for index, (slug, shop) in enumerate(shops.items()):
            owner = (slug, shop, f"owner.{slug.removeprefix('nb-jewel-')}@nbjewel.invalid", "Owner!" + secrets.token_urlsafe(18) + "9aA")
            owners.append(owner)
            env.update({f"SampleIdentity__Owners__{index}__Slug": slug, f"SampleIdentity__Owners__{index}__Email": owner[2],
                        f"SampleIdentity__Owners__{index}__Password": owner[3]})
    print("Customer registration: " + ("enabled for this temporary sample session" if args.customers else "disabled"), flush=True)
    print("Provider configuration: " + ("explicitly enabled" if args.with_services else "disabled"), flush=True)
    print("Local sample API: http://localhost:5155", flush=True)
    print("Staff email: sample.staff@nbjewel.invalid (Joyalukkas staff)", flush=True)
    print("Temporary staff password: " + password, flush=True)
    print("Password/account expire on restart. Do not save credentials in the repository or browser.", flush=True)
    os.chdir(root)
    command = ["dotnet", "run", "--project", str(root / "backend" / "NbJewel.Api"), "--no-launch-profile"]
    if not owners:
        os.execvpe("dotnet", command, env)
    process = subprocess.Popen(command, env=env)
    try:
        if not wait_for_api(process):
            print("API did not start, so the demo shops were not set up.", flush=True)
            raise SystemExit(process.wait())
        results = [(slug, shop, email, password, seed_shop(root, slug, shop, email, password)) for slug, shop, email, password in owners]
        print("\n========== Demo shops (passwords expire on restart) ==========", flush=True)
        print("ERP sign-in: http://localhost:4200", flush=True)
        for slug, shop, email, password, result in results:
            print(f"\n{shop['name']} ({shop['currency']})", flush=True)
            print(f"  Owner email:    {email}", flush=True)
            print(f"  Owner password: {password}", flush=True)
            print(f"  Shop website:   http://localhost:4300/shops/{slug}", flush=True)
            print(f"  Setup:          {result}", flush=True)
        print("==============================================================\n", flush=True)
        raise SystemExit(process.wait())
    except KeyboardInterrupt:
        raise SystemExit(process.wait())  # Ctrl+C already reached dotnet through the shared terminal


if __name__ == "__main__":
    main()
