"""Points server.json's Claude Desktop extensions at a release.

Usage: python update_server_json.py TAG SHA256SUMS SERVER_JSON REPOSITORY

TAG is the release tag, like v1.2.3. SHA256SUMS is the release's SHA256SUMS.txt. REPOSITORY is
owner/name. The script sets the version, and each mcpb package's address and SHA-256, and keeps
the rest of the file as it is. It fails if a package has no matching file in the release, or if
the release has an extension that server.json doesn't list.
"""
import json
import re
import sys

tag, sums_path, server_path, repository = sys.argv[1:5]

if not re.fullmatch(r"v\d+\.\d+\.\d+", tag):
    sys.exit(f"The tag {tag} doesn't look like v1.2.3.")
version = tag[1:]

sums = {}
with open(sums_path, encoding="utf-8") as f:
    for line in f:
        if line.strip():
            digest, name = line.split(maxsplit=1)
            # sha256sum marks files it read in binary mode with an asterisk.
            sums[name.strip().lstrip("*")] = digest.lower()

with open(server_path, encoding="utf-8") as f:
    text = f.read()
server = json.loads(text)

expected = json.loads(text)
expected["version"] = version
listed = set()
replacements = []
for old, new in zip(server["packages"], expected["packages"]):
    if old["registryType"] != "mcpb":
        continue
    match = re.search(r"-((?:win|linux|osx)-(?:x64|arm64))\.mcpb$", old["identifier"])
    if not match:
        sys.exit(f"Can't tell the RID of {old['identifier']}.")
    name = f"local-whisper-mcp-{version}-{match.group(1)}.mcpb"
    if name not in sums:
        sys.exit(f"The release has no {name}.")
    listed.add(name)
    new["identifier"] = f"https://github.com/{repository}/releases/download/{tag}/{name}"
    new["fileSha256"] = sums[name]
    replacements += [(old["identifier"], new["identifier"]), (old["fileSha256"], new["fileSha256"])]

unlisted = sorted(name for name in sums if name.endswith(".mcpb") and name not in listed)
if unlisted:
    sys.exit(f"server.json doesn't list {', '.join(unlisted)}.")

# Replacing the values in the text keeps the file's layout, so the diff shows only what changed.
for old, new in replacements:
    text = text.replace(f'"{old}"', f'"{new}"')
text = re.sub(r'^(  "version": )"[^"]*"', rf'\g<1>"{version}"', text, count=1, flags=re.M)

if json.loads(text) != expected:
    sys.exit("Updating server.json in place gave an unexpected result.")

with open(server_path, "w", encoding="utf-8", newline="\n") as f:
    f.write(text)
print(f"server.json points at {tag}.")
