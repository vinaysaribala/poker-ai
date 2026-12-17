param(
    [string]$OutputPath = "contracts/openapi/poker-api-v1.json"
)

$ErrorActionPreference = "Stop"
$baseUrl = "http://127.0.0.1:8080"

Invoke-WebRequest `
    -Uri "$baseUrl/openapi/v1.json" `
    -OutFile $OutputPath
