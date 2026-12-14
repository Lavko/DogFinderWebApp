---
name: frontend-feature
description: Implement or fix a DogFinder Angular page, component, form or feature state using PrimeNG.
---

# Frontend Feature

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Inspect the feature route, related components, design tokens and generated client. If the operation is missing, use api-contract to synchronize it. Keep generated DTOs behind the feature boundary.

2. Use standalone OnPush components and feature-scoped signals. Handle asynchronous requests so changing the selected dog cannot display a previous dog's late response. Clear sensitive state on loss of access.

3. Reuse PrimeNG controls. Cover loading, success, empty, error and unauthorized views. For maps provide a textual alternative and timestamp. Check narrow screens, keyboard navigation and accessible names.

4. Test interactions and state transitions with synthetic responses including a delayed request. Run frontend AGENTS.md checks. Exercise the route in a browser when available and report viewports, console errors and unverified states.
