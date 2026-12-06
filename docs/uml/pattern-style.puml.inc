' Shared look for the per-pattern diagrams (13-15); matches 01-current-classes.
top to bottom direction
set namespaceSeparator none
skinparam classAttributeIconSize 0
skinparam shadowing false
skinparam backgroundColor #FFFFFF
skinparam defaultFontName DejaVu Sans
skinparam defaultFontSize 14
skinparam defaultFontColor #172033
skinparam classBackgroundColor #FFFFFF
skinparam classHeaderBackgroundColor #E8F0FA
skinparam classBorderColor #52657A
skinparam classFontColor #172033
skinparam classAttributeFontColor #172033
skinparam classStereotypeFontColor #8A4B08
skinparam arrowColor #475569
skinparam arrowFontColor #172033
skinparam arrowFontSize 13
skinparam noteBackgroundColor #FFF8D6
skinparam noteBorderColor #B59A3A
skinparam legendBackgroundColor #F1F5F9
skinparam legendBorderColor #94A3B8
skinparam legendFontColor #172033
skinparam titleFontColor #172033
skinparam titleFontSize 20
skinparam nodesep 60
skinparam ranksep 70
hide empty members
hide <<pattern>> stereotype
' Pattern participants are highlighted; connected classes keep the default header.
skinparam class {
  HeaderBackgroundColor<<pattern>> #FFE2B8
}
