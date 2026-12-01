// Azure Static Web Apps (Free) for the Angular app (ADR-0019, D-391). Aspire 17 does not model Static Web Apps, so this
// is the one hand-written template (D-274). CD deploys it with `az deployment group create` before `aspire deploy`;
// running it again changes nothing. CD uploads the build with the deployment token: no repository link.

@description('Static Web App name (CAF), for example swa-finguard-prod-cus.')
param name string

@description('Management region only: Static Web Apps serves the content globally.')
param location string

@description('Resource tags; the same set as the resource group (runbook step 3), managed by this template.')
param tags object = {
  workload: 'finguard'
  env: 'prod'
  owner: 'marco-soria'
  managedBy: 'bicep'
}

resource site 'Microsoft.Web/staticSites@2024-04-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {
    // No pull request preview environments in Phase 5 (out of scope, Free allows three).
    stagingEnvironmentPolicy: 'Disabled'
  }
}

@description('The default hostname, for example <random>.azurestaticapps.net. CD prints it and smoke-tests it.')
output defaultHostname string = site.properties.defaultHostname
