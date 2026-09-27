$headers = @{
    "X-API-Key" = "test-key"
}


for ($i = 1; $i -le 80; $i++) {

    try {

        $response = Invoke-WebRequest `
            -Uri "http://localhost:5064/v1/models" `
            -Headers $headers `
            -Method GET `
            -UseBasicParsing

        Write-Host "$i -> $($response.StatusCode)"

    }
    catch {

        if ($_.Exception.Response) {

            Write-Host "$i -> $($_.Exception.Response.StatusCode.value__)"

        }

    }

}