import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from '@/app/App';

describe('App', () => {
  it('renders the foundation heading in Spanish', () => {
    render(<App />);

    expect(screen.getByRole('heading', { name: 'AutoDealership' })).toBeInTheDocument();
    expect(screen.getByText(/Etapa 0/i)).toBeInTheDocument();
  });
});
