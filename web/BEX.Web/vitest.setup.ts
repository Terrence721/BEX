// The /vitest entry extends vitest's `expect` (types/vitest.d.ts augments the
// `vitest` module); the default entry targets @jest/globals, which this tree
// does not install.
import '@testing-library/jest-dom/vitest'