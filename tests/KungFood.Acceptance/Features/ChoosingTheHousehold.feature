Feature: Choosing the household
  Someone in more than one household chooses which one the app shows.

  Scenario: A new member lands in the household they joined and switches between the two
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given "Alex Rivera" has joined my household on a second device
    When "Alex Rivera" opens their account on the second device
    Then "Alex Rivera" on the second device is in the household "Casey Cook's household"
    When "Alex Rivera" switches to the household "Alex Rivera's household" on the second device
    Then "Alex Rivera" on the second device is in the household "Alex Rivera's household"
    When "Alex Rivera" switches to the household "Casey Cook's household" on the second device
    Then "Alex Rivera" on the second device is in the household "Casey Cook's household"
