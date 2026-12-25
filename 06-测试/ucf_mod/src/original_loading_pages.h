/* original_loading_pages.h - CF(2) original map loading pages embedded for UCF MapAsset. */
#pragma once
#include "ucf.h"

/* Order is fixed; original_loading_page() returns a rooted Texture2D or 0. */
enum OriginalLoadingPage {
  ORIGINAL_LOADING_RF035_GR = 0,
  ORIGINAL_LOADING_RF035_BL = 1,
  ORIGINAL_LOADING_MEXICO205_GR = 2,
  ORIGINAL_LOADING_MEXICO205_BL = 3,
  ORIGINAL_LOADING_STORM_GR = 4,
  ORIGINAL_LOADING_STORM_BL = 5,
  ORIGINAL_LOADING_PAGE_COUNT = 6
};

P original_loading_page(int page);

