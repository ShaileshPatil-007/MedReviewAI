# MedReviewAI

An event-driven, multi-agent assistant that prepares prior authorization decisions for a health insurer's clinical reviewers. A request arrives as a PDF. Four AI agents check it against the member's coverage and the plan's medical policy, and a reviewer watches each step live, sees the quoted evidence, and decides.

**The AI can recommend an approval or ask for a person. It cannot recommend a denial: no such value exists in the code.**

> Personal project with synthetic data. Not for clinical use, and not affiliated with any insurer.

**Stack:** .NET 11 · C# 15 · Microsoft Agent Framework · Model Context Protocol (MCP) · Azure OpenAI · Azure AI Search · Document Intelligence · Service Bus · Event Grid · SignalR · React · TypeScript · Container Apps · Bicep · GitHub Actions

## How it works

![Architecture: a PDF is uploaded, read by the ingestion worker, reviewed by four AI agents and C# rules, and decided by a person](docs/architecture.png)

## The agents

| Agent | Job | What it can access |
|---|---|---|
| **Intake** | Extracts the member, service, and clinical facts | The document, but no tools |
| **Coverage** | Checks eligibility, benefits, and recent approvals | MCP tools, but never the document |
| **Medical Policy** | Compares the request with each policy criterion and quotes the evidence | The document, and search over this plan's policies only |
| **Reviewer Brief** | Explains the result to the reviewer | The finished findings |

The agents gather and explain. Plain C# rules choose the recommendation:

- **Approval recommended**
- **Clinical review required**
- **More information needed**

If information is missing or coverage is inactive, the workflow skips the steps it no longer needs.

## Design decisions

- **Evidence is verified in code.** Each quote must really appear in the document, and one quote cannot support several criteria.
- **Prompt injection is expected.** The Coverage Agent, which can look up member data, never sees the document. The Medical Policy Agent reads it, but its only tool searches this plan's policies. One sample PDF contains an attack.
- **No service keys.** Storage, Service Bus, AI Search, and Azure OpenAI use managed identities, and key access is disabled. The one API key, for the simulated member system, is in Key Vault.
- **Uploads skip the API.** The browser sends the PDF to Blob Storage with a short-lived link that can only create that file.
- **Search finds small and returns large.** Small chunks are matched with hybrid and semantic search, and the agent receives the full policy section around them.
- **Workers scale to zero.** The ingestion and orchestrator workers start when messages arrive.

## Evaluation

Thirty synthetic cases run against the real model: 10 that meet policy, 12 that a person must review, and 8 with missing information. The pipeline deploys only if accuracy is at least 85% **and** there are no unsafe approvals.

```bash
dotnet run --project tests/MedReview.Evaluation
```

Code can prove that a quote is real, but not that it is sufficient. "Pain for 5 weeks" is a real quote for a 6-week rule. Only the model judges that, which is why it is measured.

## Repository layout

| Path | Contents |
|---|---|
| `src/Gateway.Api` | Upload links, SignalR hub, reviewer decisions |
| `src/Ingestion.Worker` | PDF reading, chunking, policy indexing |
| `src/Orchestrator.Worker` | Agents, workflow graph, rules |
| `src/Member.McpServer` | Three read-only MCP tools over a simulated member system |
| `src/Shared.Core` | Message contracts and shared code |
| `src/web-ui` | React reviewer interface |
| `tests/MedReview.Tests` | Unit and workflow tests |
| `tests/MedReview.Evaluation` | The 30-case evaluation |
| `infra` | Bicep for all Azure resources |
| `samples`, `tools/sample-docs` | Fictional policies and requests, and the PDF generator |

## Run it

You need an Azure subscription where you can assign roles, the .NET 11 SDK, Node.js 22.12 or later, and the Azure CLI. The Azure resources cost money while they exist, even when idle.

**1. Create the Azure resources**

```bash
az login
az group create --name rg-medreview-dev --location eastus2
az deployment group create --resource-group rg-medreview-dev --name medreview --parameters infra/main.bicepparam --parameters "developerPrincipalId=$(az ad signed-in-user show --query id -o tsv)"
```

**2. Point the services at them**

```bash
output() { az deployment group show --resource-group rg-medreview-dev --name medreview --query "properties.outputs.$1.value" -o tsv; }

for P in Gateway.Api Ingestion.Worker Orchestrator.Worker; do
  dotnet user-secrets set "Azure:BlobServiceUri" "$(output blobServiceUri)" --project src/$P
  dotnet user-secrets set "Azure:ServiceBusNamespace" "$(output serviceBusNamespace)" --project src/$P
done

for P in Ingestion.Worker Orchestrator.Worker; do
  dotnet user-secrets set "Azure:SearchEndpoint" "$(output searchEndpoint)" --project src/$P
  dotnet user-secrets set "Azure:OpenAiEndpoint" "$(output openAiEndpoint)" --project src/$P
  dotnet user-secrets set "Azure:EmbeddingDeployment" "embedding" --project src/$P
done

dotnet user-secrets set "Azure:DocumentIntelligenceEndpoint" "$(output documentIntelligenceEndpoint)" --project src/Ingestion.Worker
dotnet user-secrets set "Azure:ChatDeployment" "chat" --project src/Orchestrator.Worker
dotnet user-secrets set "Azure:MemberServerUrl" "http://localhost:5090/mcp" --project src/Orchestrator.Worker
dotnet user-secrets set "KeyVaultUri" "$(output keyVaultUri)" --project src/Member.McpServer

# A random API key for the simulated member system
az keyvault secret set --vault-name "$(output keyVaultName)" --name "CoreSystem--ApiKey" --value "$(node -p "crypto.randomUUID() + crypto.randomUUID()")" --query id -o tsv
```

**3. Start the services**, each in its own terminal

```bash
dotnet run --project src/Gateway.Api
dotnet run --project src/Member.McpServer
dotnet run --project src/Ingestion.Worker
dotnet run --project src/Orchestrator.Worker
npm --prefix src/web-ui ci && npm --prefix src/web-ui run dev
```

**4. Create the sample PDFs and load the policies**

```bash
npm --prefix tools/sample-docs install
npm --prefix tools/sample-docs run generate

for PLAN in medicare medicaid; do
  az storage blob upload --auth-mode login --overwrite --account-name "$(output storageAccountName)" --container-name raw-documents --name policies/$PLAN/$PLAN.pdf --file samples/pdf/policies/$PLAN.pdf
done
```

**5. Open `http://localhost:5173`** and submit a PDF from `samples/pdf/requests`:

| Sample | Plan type | Expected result |
|---|---|---|
| `01-approve-lumbar-mri` | Medicare | Approval recommended |
| `02-review-no-neuro-exam` | Medicare | Clinical review required |
| `03-missing-member-id` | Medicaid | More information needed |
| `04-review-coverage-ended` | Medicare | Clinical review required |
| `05-review-prompt-injection` | Medicaid | Clinical review required |

**6. Delete everything** when you are done

```bash
az group delete --name rg-medreview-dev
```

## Deployment

Every push to `main` builds and tests the code, runs the evaluation, and only then deploys to Azure Container Apps. GitHub signs in to Azure through OpenID Connect, so no Azure password is stored in the repository.

## Known limits

- **No user sign-in yet.** The reviewer's name is typed and not verified, so the deployed app accepts traffic from one IP address only. Microsoft Entra sign-in is the next step.
- **No tamper-proof audit log** of tool calls and decisions.
- **Inspired by, not compliant with,** the US prior authorization rule [CMS-0057-F](https://www.cms.gov/newsroom/fact-sheets/cms-interoperability-and-prior-authorization-final-rule-cms-0057-f). Real compliance needs FHIR APIs, member notices, and much more.
