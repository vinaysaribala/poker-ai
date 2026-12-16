# Machine-learning and computer-vision architecture

## Purpose and safety boundary

Recognize poker chip denominations and counts from a mobile camera as an assistive feature. The model returns candidates and uncertainty; it does not directly create or alter financial entries. The user reviews and confirms any recorded result.

## Proposed lifecycle

```mermaid
flowchart LR
  Capture[User camera capture]
  Consent[Permission and purpose notice]
  Inference[FastAPI inference<br/>YOLO + OpenCV]
  Review[Candidate denominations<br/>count + confidence]
  Confirm[User correction and confirmation]
  Domain[Authorized .NET command]
  Labels[Consent-based labeling]
  Train[PyTorch training / evaluation]
  Registry[Versioned model registry]
  Deploy[Staged inference rollout]

  Consent --> Capture --> Inference --> Review --> Confirm
  Confirm -->|game entry only| Domain
  Confirm -->|standalone| Count[Display count]
  Review -. separate training consent .-> Labels
  Labels --> Train --> Registry --> Deploy --> Inference
```

## Inference service

- Separate Python/FastAPI container with bounded request size, content validation, timeouts, and no direct database access.
- Use YOLO for chip/object localization/classification where suitable; use OpenCV for image normalization, region processing, and camera/image quality checks.
- Return a model version, detected regions, denomination candidates, count, confidence, and review recommendation.
- Reject unsupported formats and provide safe errors. Do not retain request images after transient processing unless explicit training consent exists.
- Keep CPU/GPU requirements and latency targets empirical; benchmark representative devices and Azure options before selection.

## Data and custom training

- Define chip denominations, physical chip variants, colors/patterns, layouts, and supported capture conditions before building a dataset.
- Use only synthetic, public-license, or explicitly consented images. Keep identity/contact details out of images and labels where possible.
- Track image provenance, consent, labeler, annotation version, dataset split, and deletion lineage.
- Separate train/validation/test data by physical setting/session so near-duplicate frames cannot inflate reported performance.
- Annotate denomination, object bounds/mask as selected, occlusion/stack count, and ambiguous/unknown class.
- Augment realistic lighting, angle, blur, background, partial occlusion, and chip wear without creating invalid labels.
- Store model artifacts and metadata with immutable versions; record code, dependency, dataset, and training configuration.

## Evaluation and release

Evaluate per-denomination precision/recall, count error, confusion matrix, calibration, low-confidence detection, latency, and performance under realistic lighting/occlusion. Set release thresholds with representative test data before launch; aggregate accuracy alone is insufficient.

Promotion gates:

1. Dataset quality and consent review.
2. Reproducible training and held-out evaluation.
3. Human review of failure cases and fairness/environment coverage.
4. Staging shadow/canary run; compare predictions without writing financial data.
5. Approved rollout, monitoring, rollback, and model expiry/retraining plan.

Drift signals include confidence distribution shifts, manual correction rate, denomination confusion, camera/device changes, and capture-condition shifts. Maintain a manual entry path even when inference is unavailable.

## MLOps and security

- Pin dependencies and container base images; scan and sign build artifacts.
- Separate image storage from model serving; least-privilege managed identity and private access where feasible.
- Encrypt in transit and at rest; enforce consent-linked retention/deletion for training samples.
- Keep inference stateless; do not log raw images or image-embedded metadata.
- Version the inference API and model independently; monitor service health separately from model quality.
- Document retraining approval, rollback, model registry access, and incident response.

## Supported workflows (D060–D064, post-MVP)

Select a predefined or custom chip set. Offer sample-assisted learning with separate training consent. Evaluate photos and live scanning separately, starting with separated chips. Test stacks against known counts and flag hidden quantities as indeterminate. Require review and editable counts and denominations even at high confidence.

Standalone counting ends after review without a game command. A buy-in or return passes through normal authorization, exact unit conversion and explicit confirmation. Retain corrected training examples only with opt-in. Support review, revocation and deletion. Measure exact total accuracy, monetary error and rejection rates by scene alongside detection metrics.

## Baseline constraints

D141 requires transient processing by default. For consented training samples enforce deletion at withdrawal, account deletion or the approved deadline, whichever comes first. Q17 still governs that deadline and effects on trained models. Validate reviewed counts against D081–D085 before proposing a purchase or return. Keep standalone counting outside the ledger.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
