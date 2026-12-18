\# SCM-4392 Final Project



\## Project Overview

A microservices-based application developed using ASP.NET Core and deployed using Docker and Kubernetes.



\## Project Structure

\- \*\*ServiceA:\*\* Main API service.

\- \*\*ServiceB:\*\* gRPC service for ticket capacity and reservation operations.

\- \*\*WebSocketClient:\*\* Console client for real-time notifications.



\## Technologies Used

\- C# and .NET

\- REST API

\- gRPC

\- SOAP

\- WebSocket

\- JWT Authentication

\- Docker

\- Kubernetes

\- Jenkins



\## Kubernetes Deployment

Kubernetes manifests are located in:



`ServiceA/k8s`



The application uses the `scm-4392` namespace.



To deploy the manifests:



```powershell

kubectl apply -f .\\ServiceA\\k8s\\

```



To check the pods:



```powershell

kubectl get pods -n scm-4392

```



To check the services:



```powershell

kubectl get services -n scm-4392

```



\## Accessing ServiceA

To access ServiceA locally:



```powershell

kubectl port-forward service/servicea 8081:8080 -n scm-4392

```



Then open:



`http://localhost:8081/swagger`



Keep the port-forward terminal open while accessing the service.



\## Docker Images

\- `scm-4392-servicea:v3`

\- `scm-4392-serviceb:v3`



\## CI/CD

The `Jenkinsfile` defines pipeline stages for checkout, building the .NET services, building Docker images, loading images into Kubernetes, and deployment.



The pipeline requires a configured Jenkins Windows agent with .NET SDK, Docker, kubectl, and access to the Kubernetes cluster.



\*\*Note:\*\* The Jenkins pipeline is configured but has not yet been confirmed as executed.



\## Configuration and Security

\- Kubernetes namespace: `scm-4392`

\- Kubernetes secrets must be configured separately.

\- Do not commit `.env` files, passwords, or private credentials.

\- `.env.example` is provided as a configuration template.



