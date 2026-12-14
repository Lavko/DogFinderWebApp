# Frontend Instructions

## Architecture

- Use standalone Angular components.
- Organize the application by business features.
- Use lazy loading for feature routes.
- Keep components focused on presentation and interaction.
- Separate API communication from UI logic.
- Keep shared components independent of business features.

## Angular Conventions

- Use TypeScript strict mode.
- Avoid the any type.
- Use Signals for local reactive state.
- Use computed signals for derived state.
- Use RxJS for asynchronous event streams.
- Prefer inject() for dependency injection.
- Use OnPush change detection.
- Use built-in control flow syntax.
- Use reactive forms for complex forms.
- Avoid nested subscriptions.
- Ensure proper subscription cleanup.

## UI

- Use PrimeNG as the primary component library.
- Prefer existing components over custom implementations.
- Follow the application design system.
- Support mobile and desktop layouts.
- Ensure keyboard accessibility.
- Provide accessible labels for interactive elements.
- Avoid hardcoded colors and spacing.

## State Management

- Prefer feature-scoped state.
- Avoid unnecessary global state.
- Do not introduce NgRx without architectural approval.
- Keep derived state separate from source state.

## API Integration

- Use the generated API client.
- Never manually modify generated files.
- Do not duplicate generated API models.
- Handle API failures explicitly.
- Keep API-specific models out of reusable UI components.

## Required UI States

Every data-driven view must consider:

- Loading
- Success
- Empty data
- Error
- Unauthorized access

## Testing

- Test component behavior and user interactions.
- Test state transitions.
- Mock external dependencies at appropriate boundaries.
- Avoid tests coupled to implementation details.

## Validation

Run from the frontend directory:

- npm ci
- npm run lint
- npm run test:ci
- npm run build