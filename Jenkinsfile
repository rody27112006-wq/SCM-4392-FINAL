
@'
pipeline {
    agent any

    options {
        timestamps()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Build .NET Services') {
            steps {
                powershell '''
                    dotnet restore .\\ServiceA\\ServiceA.csproj
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    dotnet restore .\\ServiceB\\ServiceB.csproj
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    dotnet build .\\ServiceA\\ServiceA.csproj -c Release --no-restore
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    dotnet build .\\ServiceB\\ServiceB.csproj -c Release --no-restore
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage('Build Docker Images') {
            steps {
                powershell '''
                    docker build -f .\\ServiceA\\Dockerfile -t scm-4392-servicea:v3 .
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker build -f .\\ServiceB\\Dockerfile -t scm-4392-serviceb:v3 .
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage('Load Images into Kubernetes') {
            steps {
                powershell '''
                    docker save -o .\\servicea-v3.tar scm-4392-servicea:v3
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker save -o .\\serviceb-v3.tar scm-4392-serviceb:v3
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker cp .\\servicea-v3.tar desktop-control-plane:/tmp/servicea-v3.tar
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker cp .\\serviceb-v3.tar desktop-control-plane:/tmp/serviceb-v3.tar
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker exec desktop-control-plane ctr -n k8s.io images import /tmp/servicea-v3.tar
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    docker exec desktop-control-plane ctr -n k8s.io images import /tmp/serviceb-v3.tar
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    Remove-Item .\\servicea-v3.tar
                    Remove-Item .\\serviceb-v3.tar
                '''
            }
        }

        stage('Deploy to Kubernetes') {
            steps {
                powershell '''
                    kubectl apply -f .\\ServiceA\\k8s\\
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    kubectl rollout restart deployment/servicea -n scm-4392
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    kubectl rollout restart deployment/serviceb -n scm-4392
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    kubectl rollout status deployment/servicea -n scm-4392 --timeout=180s
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

                    kubectl rollout status deployment/serviceb -n scm-4392 --timeout=180s
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }
    }
}
'@ | Set-Content -Encoding UTF8 .\Jenkinsfile
