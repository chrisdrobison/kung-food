Feature: Seeing what happened in a shared cookbook
  When another household comments on a recipe of a cookbook, the household that has it is told, reads it in the cookbook's activity, and it is new no longer.

  Scenario: Another household comments, the household that has the cookbook reads it and it is no longer new
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I make a link to share this cookbook to comment
    Given "Alex Rivera" is signed in on a second device
    When "Alex Rivera" opens the link on the second device
    And "Alex Rivera" adds the cookbook to "Alex Rivera's household" on the second device
    And "Alex Rivera" reads the recipe "Lentil soup" on the second device
    And "Alex Rivera" comments "Needs a little more salt." on the recipe on the second device
    And I reload the page
    And I open my cookbooks
    Then the cookbook "Weeknights" says "1 new"
    When I open the cookbook "Weeknights"
    And I open its activity
    Then the activity says "Alex Rivera" of "Alex Rivera's household" commented on "Lentil soup": "Needs a little more salt.", and it is new
    When I close the activity
    And I go back to my cookbooks
    Then the cookbook "Weeknights" has nothing new
