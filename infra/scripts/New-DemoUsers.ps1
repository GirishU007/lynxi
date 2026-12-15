# infra/scripts/New-DemoUsers.ps1
# Creates the demo sign-ins in the local Keycloak: three staff and the eight fictional families.
# Every person here is made up. The password is yours to choose and is never stored in the repository.
#
#   $env:LYNXI_DEMO_PASSWORD = "<a password of at least 8 characters>"
#   .\infra\scripts\New-DemoUsers.ps1            # demo users only
#   .\infra\scripts\New-DemoUsers.ps1 -DevClient # also adds the "lynxi-dev" client the smoke test signs in through, and lets the parent app run in a local browser
#
# Safe to run again: existing users keep their account and get the password and role set again.
param([switch]$DevClient)

$ErrorActionPreference = "Stop"
$compose = Join-Path $PSScriptRoot "..\docker-compose.yml"
$password = $env:LYNXI_DEMO_PASSWORD
if (-not $password -or $password.Length -lt 8) { throw "Set LYNXI_DEMO_PASSWORD (8 characters or more) first." }
$adminPassword = if ($env:KEYCLOAK_ADMIN_PASSWORD) { $env:KEYCLOAK_ADMIN_PASSWORD } else { "lynxi-local-only" }

function Invoke-Kcadm {
    param([string[]]$Arguments, [switch]$AllowFailure, [string]$Json)
    # kcadm writes progress to the error stream; in Windows PowerShell 5 that would stop the script, so it is relaxed for this call only.
    $ErrorActionPreference = "Continue"
    # JSON goes in on standard input: Windows PowerShell 5 strips the quotes from JSON passed as an argument.
    if ($Json) { $output = $Json | & docker compose -f $compose exec -T keycloak /opt/keycloak/bin/kcadm.sh @Arguments -f - --config /tmp/kcadm.config 2>&1 }
    else { $output = & docker compose -f $compose exec -T keycloak /opt/keycloak/bin/kcadm.sh @Arguments --config /tmp/kcadm.config 2>&1 }
    if ($LASTEXITCODE -ne 0 -and -not $AllowFailure) { throw "kcadm $($Arguments[0]) failed: $output" }
    return $output
}

Invoke-Kcadm @("config", "credentials", "--server", "http://localhost:8080", "--realm", "master", "--user", "admin", "--password", $adminPassword) | Out-Null

$users = @(
    @{ Login = "claire.vasseur@lynxi.example";  First = "Claire";   Last = "Vasseur";  Role = "Ophthalmologist" },
    @{ Login = "marion.delmas@lynxi.example";   First = "Marion";   Last = "Delmas";   Role = "Orthoptist" },
    @{ Login = "admin@lynxi.example";           First = "Practice"; Last = "Admin";    Role = "PracticeAdmin" },
    @{ Login = "camille.martin@lynxi.example";  First = "Camille";  Last = "Martin";   Role = "Parent" },
    @{ Login = "thomas.bernard@lynxi.example";  First = "Thomas";   Last = "Bernard";  Role = "Parent" },
    @{ Login = "sofia.roux@lynxi.example";      First = "Sofia";    Last = "Roux";     Role = "Parent" },
    @{ Login = "julie.petit@lynxi.example";     First = "Julie";    Last = "Petit";    Role = "Parent" },
    @{ Login = "nicolas.moreau@lynxi.example";  First = "Nicolas";  Last = "Moreau";   Role = "Parent" },
    @{ Login = "elodie.fournier@lynxi.example"; First = "Elodie";   Last = "Fournier"; Role = "Parent" },
    @{ Login = "amandine.girard@lynxi.example"; First = "Amandine"; Last = "Girard";   Role = "Parent" },
    @{ Login = "karim.lefevre@lynxi.example";   First = "Karim";    Last = "Lefevre";  Role = "Parent" }
)

foreach ($u in $users) {
    Invoke-Kcadm -AllowFailure @("create", "users", "-r", "lynxi", "-s", "username=$($u.Login)", "-s", "email=$($u.Login)", "-s", "emailVerified=true",
        "-s", "enabled=true", "-s", "firstName=$($u.First)", "-s", "lastName=$($u.Last)") | Out-Null
    Invoke-Kcadm @("set-password", "-r", "lynxi", "--username", $u.Login, "--new-password", $password) | Out-Null
    Invoke-Kcadm @("add-roles", "-r", "lynxi", "--uusername", $u.Login, "--rolename", $u.Role) | Out-Null
    Write-Host ("{0,-34} {1}" -f $u.Login, $u.Role)
}

if ($DevClient) {
    Invoke-Kcadm -AllowFailure @("create", "clients", "-r", "lynxi", "-f", "/opt/lynxi/dev/dev-client.json") | Out-Null
    Write-Host "lynxi-dev client present (local smoke tests only; do not create it on a hosted demo)."
    # The parent app can run in a browser for development and its browser tests (http://localhost:8081). A phone build never uses this address.
    $found = (Invoke-Kcadm @("get", "clients", "-r", "lynxi", "-q", "clientId=lynxi-mobile", "--fields", "id", "--format", "csv", "--noquotes")) | Select-Object -Last 1
    $mobileId = "$found".Trim()
    Invoke-Kcadm @("update", "clients/$mobileId", "-r", "lynxi", "-m") -Json '{"redirectUris":["lynxi://auth","http://localhost:8081/*"],"webOrigins":["http://localhost:8081"]}' | Out-Null
    Write-Host "lynxi-mobile client also accepts http://localhost:8081 (local development only)."
}
Write-Host "Done: $($users.Count) demo users."
