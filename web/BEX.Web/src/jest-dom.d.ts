/// <reference types="@testing-library/jest-dom/vitest" />
//
// The jest-dom matchers (`toBeInTheDocument`, `toHaveTextContent`, …) are
// declared by `@testing-library/jest-dom/vitest`, which extends vitest's
// `expect`. vitest.setup.ts imports the runtime extension, but that file
// lives at the project root and is outside tsconfig.app.json's `include`
// (["src"]), so the checker never sees the augmentation. This reference
// pulls the type declarations into the program so the matchers type-check.
