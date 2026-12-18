## ReviewMark

### Purpose

DemaConsulting.ReviewMark is used to plan and report file-review status. It was chosen because
it turns the informal practice of "review before merge" into a structured process:
review-sets, review evidence, and review currency are all tracked and machine-checkable rather
than relying on manual sign-off. The repository does not enable ReviewMark enforcement in CI today (see
*Integration Pattern*): its formal reviews are AI-only, and ReviewMark evidence is reserved for human reviews.

### Features Used

- Review-plan generation (`--plan`) from `.reviewmark.yaml` review-set definitions
- Review-report generation (`--report`) documenting review coverage and currency against the
  evidence store
- Evidence-index scanning (`--index`) of PDF review evidence into an `index.json` catalog
- Enforcement mode (`--enforce`), which exits non-zero when files in a review-set are not current; the capability is
  verified by self-validation but is not enabled in the repository's CI (see *Integration Pattern*)
- Elaboration mode (`--elaborate`), which prints a review-set's ID, fingerprint, and file list for
  agent consumption
- Lint mode (`--lint`), which validates `.reviewmark.yaml` for structural and semantic issues
- Working-directory override (`--dir`)

### Integration Pattern

ReviewMark is invoked as a `dotnet tool` from these places: `lint.ps1` runs `dotnet reviewmark --lint` as an
early-detection configuration check, `.github/workflows/build.yaml` runs ReviewMark self-validation, and the same
workflow runs ReviewMark to generate `docs/code_review_plan/generated/plan.md` and
`docs/code_review_report/generated/report.md`. The workflow does **not** pass `--enforce`, so CI does not fail when a
review-set is not current and there is no review-currency gate today. This is deliberate: the repository's formal
reviews are performed by AI agents, and ReviewMark evidence (the `reviews` branch and its `index.json`) is reserved for
human reviews, so enforcement is not enabled until that branch is populated (a TODO in the workflow). The enforcement
capability is verified through ReviewMark's self-validation only. It is a stateless CLI invocation — each run reads
`.reviewmark.yaml` and the evidence source, produces its output or exit code, and exits; there is no initialization,
configuration object, or disposal step.
