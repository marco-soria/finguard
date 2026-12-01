// The demo workbook in Application Insights (D-416): requests and failures, latency, one upload end to end, AI context
// outcomes, model calls and 429s, cold starts. Deployed by CD after `aspire deploy`, which creates Application Insights.
// Queries read identifiers, timings and outcome codes only: no organization names, emails, amounts or prompts.
@description('Name of the Application Insights component the workbook reads (appi-finguard-prod-<region>).')
param appInsightsName string

param location string = resourceGroup().location

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

resource workbook 'Microsoft.Insights/workbooks@2023-06-01' = {
  // A stable name, so every deploy updates the same workbook.
  name: guid(resourceGroup().id, 'finguard-demo')
  location: location
  kind: 'shared'
  properties: {
    displayName: 'finguard-demo'
    category: 'workbook'
    sourceId: appInsights.id
    serializedData: loadTextContent('workbooks/finguard-demo.json')
  }
}

output workbookName string = workbook.name
