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

**Text filter**:
One of the four free-text filters of the overview: name, original name, project name and ID code.
_Avoid_: Search field, text search

**Word-boundary match**:
How a text filter matches: the typed text appears in the value, and neither end of it cuts into a word, where a word ends at a character that is neither letter nor digit or at a change between letter and digit. `B1` matches `B1/2`, `KB B1` and `B1a`, but not `B12` or `GB12`.
_Avoid_: Exact match, substring match, partial match

**Suggestion**:
A value offered in a text filter's dropdown while typing, shown with the number of boreholes the filter returns if it is picked.
_Avoid_: Autocomplete option, Vorschlag

**Name**:
The name a borehole is listed under in the overview, distinct from its original name and its project name.
_Avoid_: Bohrname, alternate name

**ID code**:
The value of one of a borehole's identifiers; the ID type says which identifier it is.
_Avoid_: ID-Wert, identifier value
