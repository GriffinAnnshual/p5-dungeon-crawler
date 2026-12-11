# Local Kubernetes and Argo CD attempt

**11 December 2026: paused, not a successful application deployment.**
The learner requested local Kubernetes with Argo CD, then chose to pause and ask the facilitator or IT
for approved certificates/images when the Argo CD image download failed.

## What succeeded

- Created an isolated, single-node kind cluster named `p5-emberdeep` using the existing Podman machine.
- Verified node `p5-emberdeep-control-plane` was `Ready`.
- Used kind v0.33.0, Kubernetes node v1.37.0 and kubectl v1.37.2.
- Imported the existing API release, baseline recovery image and hint image into the node.
- Installed the official Argo CD v3.2.0 Kubernetes resources into namespace `argocd`.
  The upstream source revision was `66b2f302d91a42cc151808da0eec0846bbe1062c`.
- Restored the previously selected kubectl context after kind changed it. Subsequent commands explicitly
  selected `kind-p5-emberdeep`; the existing Podman game deployment was left running.

These are infrastructure setup results, not proof that Argo CD reconciled or served Emberdeep.

## Commands executed

From the P5 repository root, in PowerShell:

```powershell
$env:KIND_EXPERIMENTAL_PROVIDER = "podman"
kind create cluster --name p5-emberdeep --wait 180s --retain
# Restore the context that was selected before cluster creation.
kubectl --context kind-p5-emberdeep get nodes -o wide

git clone --depth 1 --branch v3.2.0 --filter=blob:none --sparse `
  https://github.com/argoproj/argo-cd.git runs\local-kubernetes\argo-cd-upstream
git -C runs\local-kubernetes\argo-cd-upstream sparse-checkout set manifests
kubectl --context kind-p5-emberdeep create namespace argocd
kubectl --context kind-p5-emberdeep -n argocd apply --server-side `
  -f runs\local-kubernetes\argo-cd-upstream\manifests\install.yaml

podman save --format docker-archive -o runs\local-kubernetes\game-images.tar `
  localhost/academy-w5-api:known-good-5c241f0862aa `
  localhost/academy-w5-api:known-good-3d9f3c06caa2 `
  localhost/academy-w5-hint:known-good
kind load image-archive --name p5-emberdeep runs\local-kubernetes\game-images.tar
```

The commands above completed with exit code 0. Direct HTTPS retrieval of the installer failed;
the official pinned Git checkout supplied the manifest instead. Generated checkout/archive files remain
under git-ignored `runs\`, not in the published evidence.

## Blocker and safe paused state

Argo CD Pods reported `ErrImagePull` / `ImagePullBackOff`. The event for its main image reported:

```text
Failed to pull image "quay.io/argoproj/argocd:v3.2.0"
tls: failed to verify certificate: x509: certificate signed by unknown authority
```

TLS verification was not disabled, certificates were not changed and no alternative registry was selected.
At the learner's request, all six Argo CD Deployments and its application-controller StatefulSet were
scaled to zero to stop image-download retries:

```powershell
kubectl --context kind-p5-emberdeep -n argocd scale deployment `
  argocd-applicationset-controller argocd-dex-server argocd-notifications-controller `
  argocd-redis argocd-repo-server argocd-server --replicas=0
kubectl --context kind-p5-emberdeep -n argocd scale statefulset `
  argocd-application-controller --replicas=0
kubectl --context kind-p5-emberdeep -n argocd get deployment,statefulset
```

Verified result: all seven workloads have desired replicas `0`, and the Kubernetes node remains `Ready`.
No Argo CD Application or P5 Kubernetes workload was created. No Kubernetes game URL or successful
Argo CD screenshot is available.

## What to request from the facilitator or IT

Ask for the approved way to trust the company CA inside this local kind node, or approved image archives
and their checksums. The pinned upstream manifest references:

- `quay.io/argoproj/argocd:v3.2.0`
- `ghcr.io/dexidp/dex:v2.43.0`
- `public.ecr.aws/docker/library/redis:8.2.2-alpine`

Only the first image's certificate failure was observed; availability of the other images is not yet verified.
Do not include credentials, kubeconfig or private certificates in the repository.

## Remaining work after approval

1. Resolve approved image access and resume the paused Argo CD workloads.
2. Add the P5 manifests and a reachable Git source; verify Argo CD reports `Synced` and `Healthy`.
3. Verify explicit migration, ready Service operation, Emberdeep browser gameplay and hints.
4. Verify a restart and known-good image restore retain the saved session.
5. Capture real screenshots and update the README, evidence index and handover with the results.

The existing [Podman release evidence](release/release-record.md) remains separate from this incomplete
Kubernetes/Argo CD attempt.
