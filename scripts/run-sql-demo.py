#!/usr/bin/env python3
# Role: Starts the three-shop demo on a real SQL Server in Docker: one database per shop, owners, photos and web portals.
# It runs its own throwaway container (nbjewel-sql-demo, port 1434), never the nbjewel-sqlserver one from docker-compose.yml,
# and never reads .env or Keychain. Every run starts from fresh sample data with new passwords, printed only to this terminal.
# --public also serves the API to the hosted Vercel site through an ngrok tunnel (public demo mode, HTTPS only).
import argparse
import base64
import importlib.util
import json
import os
import re
import secrets
import shutil
import socket
import subprocess
import sys
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "backend" / "NbJewel.Api"
CONTAINER = "nbjewel-sql-demo"
LABEL = "nbjewel.demo=sql"
IMAGE = "mcr.microsoft.com/mssql/server:2022-latest"
PUBLIC_ORIGIN = "https://nb-jewel.vercel.app"

spec = importlib.util.spec_from_file_location("sample_api", ROOT / "scripts" / "run-sample-api.py")
sample_api = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sample_api)  # reuses its owner session, API wait and shop seeding over HTTP


def base_env():
    """The parent environment without any database, secret or hosting settings."""
    blocked = ("SQL", "CONNECTION", "SECRET", "PASSWORD", "TOKEN", "API_KEY")
    return {key: value for key, value in os.environ.items()
            if not any(word in key.upper() for word in blocked)
            and not key.upper().startswith(("ASPNETCORE_", "KESTREL__", "SAMPLEIDENTITY__", "SHOPOWNERS__", "PUBLICDEMO__"))
            and key.upper() not in ("URLS", "HTTP_PORTS", "HTTPS_PORTS", "TRUSTED_PROXIES", "ALLOWEDHOSTS")} | \
        {"CUTOUT_PYTHON_PATH": os.environ.get("CUTOUT_PYTHON_PATH") or sample_api.cutout_python()} | \
        {key: os.environ[key] for key in ("METAL_RATES_API_KEY",) if os.environ.get(key)}  # the one key let through: live GoldAPI quotes for the rates ticker


def docker_command():
    """Docker Desktop's context when the default one (for example an uninstalled OrbStack) does not answer."""
    for command in (["docker"], ["docker", "--context", "desktop-linux"]):
        if subprocess.run(command + ["info"], capture_output=True).returncode == 0:
            return command
    sys.exit("Docker is not running. Start Docker Desktop, wait until it says it is running, then run this again.")


def start_sql(docker, password):
    found = subprocess.run(docker + ["ps", "-a", "--filter", f"name=^{CONTAINER}$", "--format", '{{.Label "nbjewel.demo"}}'],
                           capture_output=True, text=True).stdout.strip()
    if found == "sql":
        subprocess.run(docker + ["rm", "-f", CONTAINER], capture_output=True, check=True)  # only our own throwaway container
    elif found:
        sys.exit(f"A container named {CONTAINER} exists that this script did not create. Rename or remove it yourself.")
    env = dict(os.environ, MSSQL_SA_PASSWORD=password)  # "-e NAME" copies it from here, so the password is not in the command line
    print("Starting SQL Server in Docker (the first run downloads about 1.5 GB)...", flush=True)
    subprocess.run(docker + ["run", "-d", "--name", CONTAINER, "--label", LABEL, "--platform", "linux/amd64",
                             "-e", "ACCEPT_EULA=Y", "-e", "MSSQL_SA_PASSWORD", "-p", "127.0.0.1:1434:1433", IMAGE],
                   env=env, check=True, stdout=subprocess.DEVNULL)
    probe = docker + ["exec", "-e", "SQLCMDPASSWORD", CONTAINER, "/opt/mssql-tools18/bin/sqlcmd", "-C", "-S", "localhost", "-U", "sa", "-Q", "SELECT 1"]
    for _ in range(180):
        if subprocess.run(probe, env=dict(os.environ, SQLCMDPASSWORD=password), capture_output=True).returncode == 0:
            return
        time.sleep(2)
    sys.exit("SQL Server did not become ready in 6 minutes. Check Docker Desktop, then run this again.")


def dotnet(arguments, env, check=True):
    return subprocess.run(["dotnet", "run", "--no-build", "--project", str(PROJECT), "--no-launch-profile", "--"] + arguments,
                          env=env, cwd=ROOT, check=check)


def port_free(port):
    with socket.socket() as probe:
        return probe.connect_ex(("127.0.0.1", port)) != 0


def stop(process):
    if process and process.poll() is None:
        process.terminate()
        try:
            process.wait(20)
        except subprocess.TimeoutExpired:
            process.kill()


def start_tunnel(url):
    """ngrok forwards https://<domain> to the loopback API and marks it as HTTPS for the trusted proxy check."""
    command = ["ngrok", "http", "127.0.0.1:5157", "--host-header=rewrite", "--log=stdout"] + (["--url", url] if url else [])
    tunnel = subprocess.Popen(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    for _ in range(30):
        time.sleep(1)
        try:
            with urllib.request.urlopen("http://127.0.0.1:4040/api/tunnels", timeout=2) as response:
                for item in json.load(response)["tunnels"]:
                    if item["public_url"].startswith("https://"):
                        return tunnel, item["public_url"]
        except OSError:
            pass
    stop(tunnel)
    return cloudflare_tunnel()


def cloudflare_tunnel():
    """No-account fallback when ngrok is not signed in: a Cloudflare quick tunnel. Its address changes every run."""
    if not shutil.which("cloudflared"):
        return None, None
    log = Path(os.environ.get("TMPDIR", "/tmp")) / "nbjewel-cloudflared.log"
    tunnel = subprocess.Popen(["cloudflared", "tunnel", "--no-autoupdate", "--url", "http://127.0.0.1:5157", "--http-host-header", "127.0.0.1"],
                              stdout=subprocess.DEVNULL, stderr=log.open("w"))
    for _ in range(30):
        time.sleep(1)
        found = re.search(r"https://[a-z0-9-]+\.trycloudflare\.com", log.read_text(errors="ignore"))
        if found:
            return tunnel, found.group(0)
    stop(tunnel)
    return None, None


def main():
    parser = argparse.ArgumentParser(description="Three-shop demo on SQL Server in Docker")
    parser.add_argument("--public", action="store_true", help="Also serve the API to the Vercel site through ngrok")
    parser.add_argument("--ngrok-url", help="Your reserved ngrok domain, for example https://name.ngrok-free.app (keeps the Vercel setting the same every run)")
    args = parser.parse_args()
    if not port_free(5155) or (args.public and not port_free(5157)):
        sys.exit("Port 5155 (or 5157 for --public) is in use. Stop the other NB Jewel API first.")
    docker = docker_command()

    sa_password = "Sql!" + secrets.token_urlsafe(20) + "9aA"
    start_sql(docker, sa_password)
    connection = f"Server=127.0.0.1,1434;Database=NBJewelDemo;User ID=sa;Password={sa_password};TrustServerCertificate=True;Encrypt=True"
    run = time.strftime("run-%Y%m%d-%H%M%S")
    storage = PROJECT / "App_Data" / "sql-demo-shops" / run  # a new folder each run, so old files never mix with the fresh databases
    paths = {"ITEM_ASSET_STORAGE_PATH": storage / "assets", "BUSINESS_STORAGE_PATH": storage / "businesses", "JEWELRY_STORAGE_PATH": storage / "legacy"}
    for path in paths.values():
        path.mkdir(parents=True, exist_ok=True)
    sql_env = dict(base_env(), NBJEWEL_SQL_CONNECTION=connection, NBJEWEL_IDENTITY_CONNECTION=connection, AI_PLATFORM_CONNECTION=connection,
                   Repository__Provider="Sql", SampleIdentity__Enabled="false",
                   BUSINESSES_PATH=str(ROOT / "sample-data" / "businesses.json"),  # SQL mode otherwise knows only the demo shop
                   **{key: str(value) for key, value in paths.items()})
    local_env = dict(sql_env, ASPNETCORE_ENVIRONMENT="Development", DOTNET_ENVIRONMENT="Development",
                     ASPNETCORE_URLS="http://localhost:5155", CORS_ORIGINS="http://localhost:4200,http://localhost:4300")

    print("Building the API...", flush=True)
    subprocess.run(["dotnet", "build", str(PROJECT), "-nologo", "-v", "q"], cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
    dotnet(["--setup-db", "--all-shops"], local_env)

    shops = json.loads((ROOT / "sample-data" / "demo-shops.json").read_text())["shops"]
    owners = [(slug, shop, f"owner.{slug.removeprefix('nb-jewel-')}@nbjewel.invalid", "Owner!" + secrets.token_urlsafe(18) + "9aA")
              for slug, shop in shops.items()]
    owner_env = dict(local_env)
    for index, (slug, _, email, password) in enumerate(owners):
        owner_env.update({f"ShopOwners__{index}__Slug": slug, f"ShopOwners__{index}__Email": email, f"ShopOwners__{index}__Password": password})
    dotnet(["--bootstrap-shop-owners"], owner_env)

    api = tunnel = None
    try:
        # Photos, rates and portals go in through the normal ERP API as each owner, exactly as staff would add them.
        api = subprocess.Popen(["dotnet", "run", "--no-build", "--project", str(PROJECT), "--no-launch-profile"], env=local_env, cwd=ROOT)
        if not sample_api.wait_for_api(api):
            sys.exit("The API did not start.")
        results = [(slug, shop, email, password, sample_api.seed_shop(ROOT, slug, shop, email, password, args.public)) for slug, shop, email, password in owners]
        public_url = None
        if args.public:
            stop(api)
            public_env = dict(sql_env, ASPNETCORE_ENVIRONMENT="Production", DOTNET_ENVIRONMENT="Production", PublicDemo__Enabled="true",
                              ASPNETCORE_URLS="http://127.0.0.1:5157", TRUSTED_PROXIES="127.0.0.1", AllowedHosts="nb-jewel.vercel.app;localhost;127.0.0.1",
                              APP_PUBLIC_ORIGIN=PUBLIC_ORIGIN, CORS_ORIGINS=PUBLIC_ORIGIN, AiSecurity__RequireEmailVerification="false",
                              AI_DATA_PROTECTION_SECRET=base64.b64encode(secrets.token_bytes(32)).decode())
            api = subprocess.Popen(["dotnet", "run", "--no-build", "--project", str(PROJECT), "--no-launch-profile"], env=public_env, cwd=ROOT)
            for _ in range(120):
                if not port_free(5157) or api.poll() is not None:
                    break
                time.sleep(1)
            if api.poll() is not None:
                sys.exit("The public API did not start. Read the messages above.")
            tunnel, public_url = start_tunnel(args.ngrok_url)

        line = "=" * 66
        print(f"\n{line}\nDemo shops on SQL Server in Docker (passwords change every run)\n{line}", flush=True)
        print(f"SQL Server:  127.0.0.1,1434   user sa   password {sa_password}", flush=True)
        print("Databases:   NBJewelDemo (logins and the demo shop), NBJewelDemo_nb_jewel_gold (the gold company)", flush=True)
        print("See rows:    docs/sql-demo-shops.md has the queries to run", flush=True)
        print("ERP:         " + (f"{PUBLIC_ORIGIN}/erp/sign-in" if args.public else "http://localhost:4200"), flush=True)
        for slug, shop, email, password, result in results:
            site = f"{PUBLIC_ORIGIN}/shops/{slug}" if args.public else f"http://localhost:4300/shops/{slug}"
            print(f"\n{shop['name']} ({shop['currency']})\n  Owner email:    {email}\n  Owner password: {password}\n  Shop website:   {site}\n  Setup:          {result}", flush=True)
        if args.public:
            print(f"\nTunnel:        {public_url or 'did not start (sign ngrok in, or brew install cloudflared, then try again)'}", flush=True)
            print("Vercel nb-jewel project, Settings, Environment Variables: NBJEWEL_API_UPSTREAM must equal this tunnel address.", flush=True)
        print(f"{line}\nCtrl+C stops the API. The SQL container keeps running so you can inspect it; the next run replaces it.\n", flush=True)
        api.wait()
    except KeyboardInterrupt:
        pass
    finally:
        stop(api)
        stop(tunnel)


if __name__ == "__main__":
    main()
