import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';

export interface SavedTravelItem {
  id: string;
  kind: 'tour' | 'package' | 'hotel';
  title: string;
  subtitle: string;
  priceLabel: string;
  href: string;
  imageUrl?: string | null;
}

interface FavoritesContextValue {
  items: SavedTravelItem[];
  isSaved: (id: string) => boolean;
  toggleSaved: (item: SavedTravelItem) => boolean;
  removeSaved: (id: string) => void;
  clearSaved: () => void;
}

const STORAGE_KEY = 'dmgo_saved_wishlist_v1';

function readInitialSaved(): SavedTravelItem[] {
  if (typeof window === 'undefined') return [];
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? (parsed as SavedTravelItem[]) : [];
  } catch {
    return [];
  }
}

const fallbackContext: FavoritesContextValue = {
  items: [],
  isSaved: () => false,
  toggleSaved: () => false,
  removeSaved: () => {},
  clearSaved: () => {},
};

const FavoritesContext = createContext<FavoritesContextValue>(fallbackContext);

export const FavoritesProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [items, setItems] = useState<SavedTravelItem[]>(readInitialSaved);

  useEffect(() => {
    try {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
    } catch {
      // Ignora cuotas o modo privado restringido
    }
  }, [items]);

  const isSaved = useCallback(
    (id: string) => items.some((entry) => entry.id === id),
    [items]
  );

  const toggleSaved = useCallback((item: SavedTravelItem): boolean => {
    let added = false;
    setItems((prev) => {
      if (prev.some((entry) => entry.id === item.id)) {
        added = false;
        return prev.filter((entry) => entry.id !== item.id);
      }
      added = true;
      return [item, ...prev].slice(0, 24);
    });
    return added;
  }, []);

  const removeSaved = useCallback((id: string) => {
    setItems((prev) => prev.filter((entry) => entry.id !== id));
  }, []);

  const clearSaved = useCallback(() => {
    setItems([]);
  }, []);

  return (
    <FavoritesContext.Provider value={{ items, isSaved, toggleSaved, removeSaved, clearSaved }}>
      {children}
    </FavoritesContext.Provider>
  );
};

export function useFavorites(): FavoritesContextValue {
  return useContext(FavoritesContext);
}
