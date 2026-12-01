# swissgeol boreholes

Records, edits and publishes boreholes and their stratigraphy for the Swiss geological survey.

## Language

### Location

**Location info**:
The country, canton and municipality a borehole lies in, always derived from its original coordinates and never entered by hand.
_Avoid_: Address, place

**Municipality**:
The municipality whose boundaries contain the borehole today, not the one at the time of drilling.
_Avoid_: City, Gemeinde, commune

**Canton**:
The canton whose boundaries contain the borehole today.

**Country**:
The country whose boundaries contain the borehole today; Switzerland or Liechtenstein for points inside the swisstopo boundary data.

### Overview filters

**Range filter**:
A filter with an optional lower bound and an optional upper bound. The depth filters take numbers, the restriction until filter takes dates.
_Avoid_: Number field, min/max filter

**Filter link**:
An overview address that carries filters, for example a bookmark or a link shared with a colleague.
_Avoid_: Deep link, URL params

**Restored filters**:
The filters brought back from the browser session when the overview opens with no filters in its address.
_Avoid_: Saved filters, session params
