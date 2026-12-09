# VPS deploy (`ms-prod-1`)

How FinGuard reaches the VPS after a merge to `main`, and how to roll back (D-504, D-505, D-509). Server setup, the
Tailscale ACL, backups and the monthly checklist live in `marcosoria-infra` (`docs/runbooks/`).

## How a deploy runs
1. A push to `main` runs `ci.yml`. When it succeeds, `images.yml` builds both images once, smoke-tests them, pushes the
   full-SHA tags and moves `main` to the same digests.
2. The `deploy` job in `images.yml` starts after the `images` job, in the GitHub environment `production`, in the
   concurrency group `ms-prod-finguard` (runs queue, never cancel each other). By hand: run `images` with
   `deploy: true`.
3. **Gate.** The first step reads `DEPLOY_ENABLED` and asks the API for the head of `main`. It writes one line to the
   job summary and stops the deploy unless both hold:
   - `Skipped: disabled` when `DEPLOY_ENABLED` is not `true`;
   - `Skipped: stale commit` when the commit is no longer the head of `main` (the newer run deploys);
   - `Deploying <sha>` otherwise.
   The variable is read in a step because environment variables are not available to a job-level `if`.
4. **Tailscale.** `tailscale/github-action` joins the tailnet with the OAuth client (secrets `TS_OAUTH_CLIENT_ID`,
   `TS_OAUTH_SECRET`) as an ephemeral, preauthorized node tagged `tag:ci`. The ACL allows `tag:ci` only
   `ms-prod-1:3000`. The node is removed when the job ends.
5. **Dokploy.** `POST http://<DOKPLOY_HOST>:3000/api/compose.deploy` with `{"composeId": <DOKPLOY_COMPOSE_ID>}` and the
   `x-api-key` header (secret `DOKPLOY_API_KEY`). `curl --fail-with-body` fails the job on any non-2xx answer. Dokploy
   keeps `IMAGE_TAG=main` with `pull_policy: always`, so it pulls the images just moved to this SHA.
6. **Verification.** The job checks out `marco-soria/marcosoria-infra` at a pinned commit and runs
   `scripts/verify-release.ps1 -Url <APP_URL> -Sha <full sha> -WaitSeconds 300`: it polls `/version.json`,
   `/api/v1/version` and `/health` until they serve the SHA, then runs the eight checks. The receipt goes to the job
   summary; a non-zero exit fails the job. "Dokploy accepted" alone is never a success.

Configuration (environment `production`; no values in the repository): secrets `TS_OAUTH_CLIENT_ID`,
`TS_OAUTH_SECRET`, `DOKPLOY_API_KEY`; variables `DEPLOY_ENABLED`, `DOKPLOY_HOST` (`ms-prod-1`), `DOKPLOY_COMPOSE_ID`,
`APP_URL` (`https://finguard.marcosoria.dev`). The Dokploy API key has an expiry: renew it before that date.

To move the verification script, change the pinned `ref` of the `marcosoria-infra` checkout in `images.yml` in a PR.

## Roll back
Rollback is by full SHA in Dokploy, never by editing the workflow:
1. Find the last good full SHA (an earlier green `deploy` receipt, or the GHCR full-SHA tags).
2. In Dokploy, open the FinGuard compose service, set `IMAGE_TAG` to that full SHA and click **Deploy**.
3. Verify: `pwsh scripts/verify-release.ps1 -Url https://finguard.marcosoria.dev -Sha <that sha> -WaitSeconds 300`
   from `marcosoria-infra`.
4. Fix forward on `main`. Before the next CI deploy, set `IMAGE_TAG` back to `main` and click **Deploy** (or let the
   next merge deploy). While `IMAGE_TAG` holds a SHA, CI deploys keep redeploying that SHA and their verification
   fails; set `DEPLOY_ENABLED=false` if the rollback must hold for a while.

## Troubleshooting
- The Dokploy call fails with "could not resolve host ms-prod-1": MagicDNS was not active in the runner. Check the
  Tailscale action's DNS setting (no `--accept-dns=false` in `args`) and that MagicDNS is on for the tailnet.
- The Dokploy call times out or is refused: check the ACL test for `tag:ci` to `ms-prod-1:3000` and that the node
  joined with `tag:ci` (Tailscale admin console, Machines).
- `401` or `403` from Dokploy: the API key expired or belongs to another repository; create a new one and update the
  `DOKPLOY_API_KEY` secret.
- Verification times out on the SHA: Dokploy did not pull the new images. Check `IMAGE_TAG=main` on the service and the
  deployment log in Dokploy.
